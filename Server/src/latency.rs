// Fixed-size histograms. A sample costs no allocation or sorting on the IPC path.
// Percentiles report the upper end of the bin (1, 2, 4, 8, ... microseconds).
use red_native_world::engine::{CheckpointWriter, Engine};
use serde_json::{Value, json};
use std::time::Duration;

#[derive(Default)]
pub struct Histogram {
    bins: [u64; 32],
    count: u64,
    max_us: u64,
}
impl Histogram {
    pub fn record(&mut self, elapsed: Duration) {
        let us = elapsed.as_micros() as u64;
        let bin = u64::BITS - us.saturating_sub(1).leading_zeros();
        self.bins[(bin as usize).min(self.bins.len() - 1)] += 1;
        self.count += 1;
        self.max_us = self.max_us.max(us);
    }
    fn percentile(&self, p: u64) -> u64 {
        let rank = (self.count * p).div_ceil(100);
        let mut seen = 0;
        for (i, n) in self.bins.iter().enumerate() {
            seen += n;
            if seen >= rank && i + 1 < self.bins.len() {
                return (1u64 << i).min(self.max_us);
            }
        }
        self.max_us
    }
    fn summary(&self) -> Value {
        json!({"count":self.count, "p95_le":self.percentile(95), "p99_le":self.percentile(99), "max":self.max_us})
    }
}

#[derive(Default)]
pub struct Metrics {
    pub tick_late: Histogram,
    pub step: Histogram,
    pub capture: Histogram,
    pub skipped: u64,
    requests: Histogram,
    large_replies: Histogram,
}
impl Metrics {
    pub fn request(&mut self, elapsed: Duration, bytes: usize) {
        self.requests.record(elapsed);
        // Full snapshots must remain visible even when thousands of small input
        // replies per second dominate the request percentiles.
        if bytes >= 4096 {
            self.large_replies.record(elapsed);
        }
    }
    pub fn report(&mut self, engine: &Engine, writer: &CheckpointWriter) {
        let rooms: serde_json::Map<String, Value> = engine
            .rooms
            .iter()
            .filter(|(_, room)| room.len() > 0)
            .map(|(name, room)| (name.clone(), room.input_metrics()))
            .collect();
        let report = json!({
            "tick_late_us": self.tick_late.summary(), "skipped_ticks": self.skipped,
            "step_us": self.step.summary(), "request_us": self.requests.summary(),
            "large_reply_us": self.large_replies.summary(), "save_capture_us": self.capture.summary(),
            "save_io": writer.metrics(), "input": rooms,
        });
        eprintln!("world_latency {report}");
        *self = Self::default();
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn request_tail_and_snapshot_times_are_separate_and_bounded() {
        let mut m = Metrics::default();
        assert_eq!(m.requests.percentile(95), 0);
        for _ in 0..99 {
            m.request(Duration::from_micros(3), 64);
        }
        m.request(Duration::from_micros(1800), 85000);
        assert_eq!(m.requests.percentile(99), 4);
        assert_eq!(m.large_replies.percentile(95), 1800);
        assert_eq!(m.requests.max_us, 1800);
        assert_eq!(m.large_replies.count, 1);
    }
}
