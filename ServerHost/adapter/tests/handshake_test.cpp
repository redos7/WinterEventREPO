// From ServerHost/adapter with build/adapter configured, link the same ENet as the adapter:
// c++ -std=c++23 -O2 -I build/adapter/_deps/luxonserver-src/Luxon/include tests/handshake_test.cpp build/adapter/_deps/luxonserver-build/Luxon/libluxon_enet.a -o handshake_test
#include <luxon/enet_peer.hpp>
#include <algorithm>
#include <array>
#include <chrono>
#include <thread>
#include <poll.h>
#include <cstdio>
#include <cstdlib>

using namespace luxon::enet;

static void require(bool ok, const char *reason) {
  if (!ok) {
    std::fprintf(stderr, "FAIL %s\n", reason);
    std::exit(1);
  }
}

int main() {
  // Use a private loopback sink. Feed commands directly so ordering does not
  // depend on scheduling, socket delays or the retransmission timer.
  const int fd = socket(AF_INET, SOCK_DGRAM, 0);
  auto endpoint = EnetEndpoint::from("127.0.0.1", 0).value();
  auto address = reinterpret_cast<sockaddr *>(&endpoint.addr);
  require(fd >= 0 && bind(fd, address, endpoint.len) == 0 &&
          getsockname(fd, address, &endpoint.len) == 0, "loopback bind");
  UdpSocket socket(fd);
  EnetPeer peer(EnetPeerConfig{});
  EnetPacketHeader header{};
  header.challenge = 123;
  peer.attach_server_side(socket, endpoint, 1, header.challenge);
  require(peer.state() == EnetConnectionState::Connecting && peer.bytes_out() > 0, "VerifyConnect sent");

  // Use the timestamp from the actual VerifyConnect datagram. Even an
  // immediate loopback reply should leave enough room for network jitter.
  EnetEndpoint sender{};
  DatagramBuffer packet{};
  pollfd descriptor{fd, POLLIN, 0};
  require(poll(&descriptor, 1, 1000) > 0, "VerifyConnect receive timeout");
  const auto received = socket.recv_from(packet.data(), packet.size(), sender);
  require(received > 0, "missing loopback VerifyConnect");
  EnetPacketHeader verify{};
  auto outgoing = parse_packet({packet.data(), received}, verify);
  require(outgoing.size() == 1 && outgoing.front().header.command_type == EnetCommandType::VerifyConnect,
          "unexpected initial datagram");

  auto feed = [&](EnetCommand &cmd) {
    peer.handle_incoming_packet(header, {&cmd, 1}, compute_command_length(cmd) + 12);
    require(peer.service_fast(), "flush acknowledgements");
  };
  EnetCommand init{};
  init.header.command_type = EnetCommandType::SendReliable;
  init.header.flags = FlagValue::Reliable;
  init.header.reliable_seq = 1;
  const uint8_t payload[] = {0xF3, 0x00};
  init.set_payload(payload);

  // The client sent this before its acknowledgement of VerifyConnect reached
  // us. Acknowledging and dropping it leaves both sides waiting indefinitely.
  const auto sent = peer.bytes_out();
  feed(init);
  require(!peer.dispatch_one(), "dispatched data before connection");
  require(peer.bytes_out() == sent, "acknowledged discarded init before VerifyConnect ACK");

  EnetCommand ack{};
  ack.header.command_type = EnetCommandType::Acknowledge;
  ack.header.channel_id = 255;
  ack.ack_received_reliable_sequence_number = 1;
  ack.ack_received_sent_time = verify.sent_time;
  const int before = peer.get_server_time() - static_cast<int>(verify.sent_time);
  feed(ack);
  const int after = peer.get_server_time() - static_cast<int>(verify.sent_time);
  require(peer.state() == EnetConnectionState::Connected, "VerifyConnect ACK ignored");
  int deliveries = 0;
  peer.on_payload_command = [&](EnetCommand &&cmd) {
    require(cmd.header.reliable_seq == 1 && cmd.get_payload_size() == sizeof(payload), "wrong payload");
    ++deliveries;
  };
  feed(init);
  require(peer.bytes_out() > sent && peer.dispatch_one() && deliveries == 1, "retry not delivered");
  feed(init);
  require(!peer.dispatch_one() && deliveries == 1, "duplicate init delivered");
  std::puts("PASS lost VerifyConnect ACK, retry delivered once, duplicate ignored");
  const int rtt = peer.round_trip_time();
  require(std::max(40, before) <= rtt && rtt <= std::max(40, after), "server RTT not seeded by VerifyConnect ACK");
  require(peer.round_trip_variance() == std::max(15, rtt / 4), "initial RTT variance");
  std::puts("PASS opening RTT is measured and bounded");

  // Drop the ACKs of five channel-zero messages. Only the opening four
  // should retry on the second interval. The fifth backs off normally.
  for (int i = 0; i < 5; ++i) require(peer.send_payload(payload, {}), "send test command");
  require(peer.service(), "send burst");
  const auto interval = std::chrono::milliseconds(rtt + 4 * peer.round_trip_variance() + 20);
  auto step = [&] {
    std::this_thread::sleep_for(interval);
    const auto previous = peer.bytes_out();
    require(peer.service(), "retry service");
    return peer.bytes_out() - previous;
  };
  const auto all = step();
  const auto early = step();
  require(early > 0 && all - early == compute_command_length(init), "ordinary traffic must back off");
  require(step() == all, "opening retries must persist across two losses");
  require(step() == 0, "opening retries must eventually back off");
  std::puts("PASS only opening control commands get bounded fast retries");

  // A fresh server socket has no RTT sample. Lose its first VerifyConnect
  // and check that only two probes precede the longer interval.
  EnetPeer silent(EnetPeerConfig{});
  silent.attach_server_side(socket, endpoint, 2, header.challenge);
  auto retry = [](EnetPeer &p) {
    const auto sent = p.bytes_out();
    std::this_thread::sleep_for(std::chrono::milliseconds(120));
    require(p.service(), "retry service");
    return p.bytes_out() - sent;
  };
  const auto size = silent.bytes_out();
  require(retry(silent) == size, "missing first VerifyConnect probe");
  require(retry(silent) == size, "missing second VerifyConnect probe");
  require(retry(silent) == 0, "silent peer should return to conservative interval");
  require(retry(silent) == size, "silent peer lost ordinary VerifyConnect retry");
  std::puts("PASS VerifyConnect recovery and conservative fallback");

  // Echo the wire timestamp. Sampling a later clock value here can be
  // one tick off, forcing the conservative fallback in a timing test.
  auto verify_time = [&](int id) {
    while (poll(&descriptor, 1, 1000) > 0) {
      auto n = socket.recv_from(packet.data(), packet.size(), sender);
      EnetPacketHeader h{};
      auto commands = parse_packet({packet.data(), n}, h);
      if (h.peer_id == id && commands.size() == 1 && commands[0].header.command_type == EnetCommandType::VerifyConnect)
        return h.sent_time;
    }
    require(false, "missing VerifyConnect timestamp");
    return uint32_t{};
  };

  // A fragmented response can lose only part of the message. Acknowledge
  // its first packet and require only the two remaining fragments to retry.
  EnetPeer joining(EnetPeerConfig{});
  joining.attach_server_side(socket, endpoint, 3, header.challenge);
  ack.ack_received_sent_time = verify_time(3);
  joining.handle_incoming_packet(header, {&ack, 1}, compute_command_length(ack) + 12);
  require(joining.state() == EnetConnectionState::Connected, "room peer handshake");
  joining.set_admission_pending(true);
  const std::array<uint8_t, 3000> response{};
  require(joining.send_payload(response, {}) && joining.service(), "send fragmented room reply");
  ack.header.channel_id = 0;
  ack.ack_received_sent_time = joining.get_server_time();
  joining.handle_incoming_packet(header, {&ack, 1}, compute_command_length(ack) + 12);
  const auto lost = retry(joining);
  require(lost > 1500 && lost < 2500, "acknowledged room fragment retransmitted");
  require(retry(joining) == lost, "missing room fragments not retried");
  joining.set_admission_pending(false);
  require(retry(joining) == lost && retry(joining) == 0, "backoff after room entry");
  std::puts("PASS room fragments retry selectively and normal backoff resumes");

  // Deliver the second fragment's ACK just before servicing overdue retries.
  // Repeated ACKs used to postpone the first fragment indefinitely.
  EnetPeer delayed(EnetPeerConfig{});
  delayed.attach_server_side(socket, endpoint, 4, header.challenge);
  ack.header.channel_id = 255;
  ack.ack_received_sent_time = verify_time(4);
  delayed.handle_incoming_packet(header, {&ack, 1}, compute_command_length(ack) + 12);
  require(delayed.state() == EnetConnectionState::Connected, "delayed peer handshake");
  delayed.set_admission_pending(true);
  require(delayed.send_payload(response, {}) && delayed.service(), "send delayed room reply");
  ack.header.channel_id = 0;
  ack.ack_received_reliable_sequence_number = 2;
  ack.ack_received_sent_time = delayed.get_server_time();
  std::this_thread::sleep_for(std::chrono::milliseconds(120));
  delayed.handle_incoming_packet(header, {&ack, 1}, compute_command_length(ack) + 12);
  const auto before_retry = delayed.bytes_out();
  require(delayed.service(), "delayed fragment service");
  require(delayed.bytes_out() - before_retry == lost, "late ACK postponed outstanding fragment retry");
  std::puts("PASS late ACK preserves retry deadline for both missing fragments");

  // The first VerifyConnect may be acknowledged after the server's first
  // probe. Its original timestamp still yields a valid round trip.
  EnetPeer slow(EnetPeerConfig{});
  slow.attach_server_side(socket, endpoint, 5, header.challenge);
  ack.header.channel_id = 255;
  ack.ack_received_reliable_sequence_number = 1;
  ack.ack_received_sent_time = verify_time(5);
  require(retry(slow) == size, "delayed VerifyConnect not retried");
  const auto earliest = slow.get_server_time() - ack.ack_received_sent_time;
  slow.handle_incoming_packet(header, {&ack, 1}, compute_command_length(ack) + 12);
  const auto latest = slow.get_server_time() - ack.ack_received_sent_time;
  require(slow.state() == EnetConnectionState::Connected &&
          earliest <= slow.round_trip_time() && slow.round_trip_time() <= latest,
          "delayed opening ACK lost the measured round trip");
  std::puts("PASS original opening ACK still supplies a sample after a probe");

  // This connection measured at least 120 ms. Only the first small
  // command qualifies: the second is too large and the third too late.
  // The probe must return to the measured interval for its next wait.
  const std::array<uint8_t, 513> large_control{};
  require(slow.send_payload(payload, {}) && slow.send_payload(large_control, {}) &&
          slow.send_payload(payload, {}) && slow.service(), "send opening controls");
  const auto one = 12 + compute_command_length(init);
  require(retry(slow) == one, "missing selective early control probe");
  require(retry(slow) == one + 12 + large_control.size(), "probe did not restore measured timing");
  require(retry(slow) == one, "early control did not resume normal retries");
  std::puts("PASS only the small opening command probes once before normal backoff");

  // Hold back fragments and acknowledge a later one. An early resend
  // is only warranted for a sufficiently large gap during admission.
  auto gap_bytes = [&](int id, bool pending, int later, bool reordered) {
    EnetPeer gap(EnetPeerConfig{});
    gap.attach_server_side(socket, endpoint, id, header.challenge);
    ack.header.channel_id = 255;
    ack.ack_received_reliable_sequence_number = 1;
    ack.ack_received_sent_time = verify_time(id);
    gap.handle_incoming_packet(header, {&ack, 1}, compute_command_length(ack) + 12);
    require(gap.state() == EnetConnectionState::Connected, "gap peer handshake");
    gap.set_admission_pending(pending);
    const std::array<uint8_t, 5000> full{};
    require(gap.send_payload(full, {}) && gap.service(), "send room fragments");
    const auto sent_room = gap.bytes_out();
    ack.header.channel_id = 0;
    ack.ack_received_reliable_sequence_number = later;
    ack.ack_received_sent_time = gap.get_server_time();
    gap.handle_incoming_packet(header, {&ack, 1}, compute_command_length(ack) + 12);
    require(gap.service() && gap.bytes_out() == sent_room, "no grace for reordered fragments");
    if (reordered) {
      ack.ack_received_reliable_sequence_number = 1;
      gap.handle_incoming_packet(header, {&ack, 1}, compute_command_length(ack) + 12);
    }
    std::this_thread::sleep_for(std::chrono::milliseconds(30));
    require(gap.service(), "gap service");
    return gap.bytes_out() - sent_room;
  };
  require(!gap_bytes(6, false, 4, false), "ordinary traffic got an early resend");
  require(!gap_bytes(7, true, 3, false), "small fragment gap caused an early resend");
  require(!gap_bytes(8, true, 4, true), "reordered fragment was resent after its ACK");
  const auto resent = gap_bytes(9, true, 4, false);
  require(resent > 1000 && resent < 1500, "expected only the missing leading fragment");
  std::puts("PASS admission gap retries only the missing leading fragment");
  close(fd);
}
