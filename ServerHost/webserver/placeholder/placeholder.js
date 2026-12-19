"use strict";
(async () => {
  const box = document.getElementById("status");
  try {
    const s = await (await fetch("/api/public/status", {cache: "no-store"})).json();
    const v = s.server || {};
    box.textContent = "";
    const line = (t) => { const p = document.createElement("div"); p.textContent = t; box.append(p); };
    line((v.online ? "Online" : "Offline") + (v.name ? " · " + v.name : ""));
    if (v.address) line("Address: " + v.address + ":" + v.port + (v.room ? " · room " + v.room : ""));
    line("Players: " + ((s.players || {}).count || 0) + (v.capacity ? " / " + v.capacity : ""));
    for (const p of (s.players || {}).list || []) line("· " + p.name);
  } catch (e) {
    box.textContent = "Server status unavailable.";
  }
})();
