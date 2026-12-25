const audio = document.getElementById("audio");
let stations = [];
let current = null;
let refreshTimer = null;
let snowEnabled = localStorage.getItem("snowfall") !== "0";
let snowFrame = 0;
const snowFlakes = [];

function $(id) { return document.getElementById(id); }

async function asset(name) {
  return "file://" + await window.wao.invoke("asset", name);
}

function show(id, visible) {
  $(id).classList.toggle("hidden", !visible);
}

async function loadDevices() {
  const devices = await navigator.mediaDevices.enumerateDevices();
  const select = $("device");
  const saved = localStorage.getItem("outputDevice");
  select.innerHTML = "";
  devices.filter((item) => item.kind === "audiooutput").forEach((item) => {
    const option = document.createElement("option");
    option.value = item.deviceId;
    option.textContent = item.label || "Ausgabegerät";
    select.appendChild(option);
  });
  if (saved && [...select.options].some((option) => option.value === saved)) {
    select.value = saved;
  }
}

async function applyOutput() {
  if (audio.setSinkId && $("device").value) {
    try { await audio.setSinkId($("device").value); } catch (err) {}
  }
}

async function refresh() {
  if (!current) return;
  try {
    const data = await window.wao.invoke("snapshot", current.id);
    $("status-line").textContent = data.status;
    if (data.djName) {
      $("dj-name").textContent = data.djName;
      $("show-name").textContent = data.showName || "-";
      $("genre").textContent = data.genre || "-";
    } else {
      $("dj-name").textContent = "Playlist";
      $("show-name").textContent = "Aktuell ist kein DJ live";
      $("genre").textContent = (current && current.hint) || "-";
    }
    $("track-artist").textContent = data.artist || "-";
    $("track-title").textContent = data.remix ? data.title + " (" + data.remix + ")" : (data.title || "-");
    if (data.cover) $("cover").src = data.cover;
    if (data.djImage) {
      $("dj-image").src = data.djImage;
      $("dj-image").classList.remove("hidden");
    } else {
      $("dj-image").removeAttribute("src");
      $("dj-image").classList.add("hidden");
    }
    if (data.liveUntil) {
      const until = new Date(data.liveUntil);
      $("live-until").textContent = "Live bis " + until.toLocaleTimeString("de-DE", { hour: "2-digit", minute: "2-digit" });
      $("live-until").classList.remove("hidden");
      if (current && current.accent) $("live-until").style.color = current.accent;
    } else {
      $("live-until").textContent = "";
      $("live-until").classList.add("hidden");
    }
    if (data.next) {
      const start = new Date(data.next.start);
      const end = new Date(data.next.end);
      $("next-time").textContent = start.toLocaleTimeString("de-DE", { hour: "2-digit", minute: "2-digit" }) + " - " + end.toLocaleTimeString("de-DE", { hour: "2-digit", minute: "2-digit" });
      $("next-dj").textContent = data.next.djName || "-";
      $("next-show").textContent = data.next.showName || "-";
      if (data.next.djImage) {
        $("next-image").src = data.next.djImage;
        $("next-image").classList.remove("hidden");
      } else {
        $("next-image").removeAttribute("src");
        $("next-image").classList.add("hidden");
      }
    } else {
      $("next-time").textContent = "-";
      $("next-dj").textContent = "-";
      $("next-show").textContent = "Keine weitere Show geplant";
      $("next-image").removeAttribute("src");
      $("next-image").classList.add("hidden");
    }
    $("history").innerHTML = (data.recent || []).map((item) => "<div>" + (item.artist || "") + " – " + (item.title || "") + "</div>").join("");
  } catch (err) {
    $("status-line").textContent = "Metadaten konnten nicht geladen werden.";
  }
}

async function openStation(station) {
  current = station;
  show("select", false);
  show("player", true);
  $("station-logo").src = await asset(station.logo);
  $("greeting").textContent = "";
  $("dj-image").removeAttribute("src");
  $("dj-image").classList.add("hidden");
  $("live-until").textContent = "";
  $("live-until").classList.add("hidden");
  $("next-image").removeAttribute("src");
  $("next-image").classList.add("hidden");
  audio.src = station.stream;
  audio.volume = Number($("volume").value) / 100;
  await applyOutput();
  try { await audio.play(); $("play-btn").textContent = "Pause"; } catch (err) { $("play-btn").textContent = "Play"; }
  await refresh();
  clearInterval(refreshTimer);
  refreshTimer = setInterval(refresh, 15000);
}

function applySnow(enabled) {
  snowEnabled = enabled;
  localStorage.setItem("snowfall", enabled ? "1" : "0");
  $("select-snow").checked = enabled;
  $("player-snow").checked = enabled;
  $("snow").style.display = enabled ? "block" : "none";
  if (enabled && !snowFrame) startSnow();
}

function startSnow() {
  const canvas = $("snow");
  const ctx = canvas.getContext("2d");
  const resize = () => {
    canvas.width = window.innerWidth;
    canvas.height = window.innerHeight;
  };
  resize();
  window.addEventListener("resize", resize);
  if (!snowFlakes.length) {
    for (let i = 0; i < 70; i++) {
      snowFlakes.push({
        x: Math.random() * canvas.width,
        y: Math.random() * canvas.height,
        r: 1 + Math.random() * 2.4,
        s: 0.6 + Math.random() * 1.4
      });
    }
  }
  const tick = () => {
    if (!snowEnabled) {
      snowFrame = 0;
      ctx.clearRect(0, 0, canvas.width, canvas.height);
      return;
    }
    ctx.clearRect(0, 0, canvas.width, canvas.height);
    ctx.fillStyle = "rgba(255,255,255,0.85)";
    for (const flake of snowFlakes) {
      flake.y += flake.s;
      flake.x += Math.sin(flake.y / 28) * 0.4;
      if (flake.y > canvas.height) {
        flake.y = -4;
        flake.x = Math.random() * canvas.width;
      }
      ctx.beginPath();
      ctx.arc(flake.x, flake.y, flake.r, 0, Math.PI * 2);
      ctx.fill();
    }
    snowFrame = requestAnimationFrame(tick);
  };
  snowFrame = requestAnimationFrame(tick);
}

async function boot() {
  stations = await window.wao.invoke("stations");
  $("header-logo").src = await asset("wao-player-logo.png");
  applySnow(snowEnabled);
  $("select-snow").onchange = () => applySnow($("select-snow").checked);
  $("player-snow").onchange = () => applySnow($("player-snow").checked);
  $("stations").innerHTML = "";
  for (const station of stations) {
    const card = document.createElement("div");
    card.className = "station";
    card.innerHTML = "<img alt='' /><h2></h2><p></p>";
    card.querySelector("img").src = await asset(station.logo);
    card.querySelector("h2").textContent = station.name;
    card.querySelector("p").textContent = station.hint;
    card.style.borderColor = station.accent;
    card.addEventListener("click", () => openStation(station));
    $("stations").appendChild(card);
  }
  await loadDevices();
  const update = await window.wao.invoke("update");
  if (update) {
    $("update").classList.remove("hidden");
    $("update").textContent = "Update verfügbar: " + update.version;
    $("update").onclick = () => window.wao.invoke("open", update.url);
  }
}

$("switch-btn").onclick = () => {
  audio.pause();
  clearInterval(refreshTimer);
  show("player", false);
  show("select", true);
};
$("play-btn").onclick = async () => {
  if (audio.paused) { await audio.play(); $("play-btn").textContent = "Pause"; }
  else { audio.pause(); $("play-btn").textContent = "Play"; }
};
$("mute-btn").onclick = () => { audio.muted = !audio.muted; $("mute-btn").textContent = audio.muted ? "Ton an" : "Mute"; };
$("volume").oninput = () => { audio.volume = Number($("volume").value) / 100; localStorage.setItem("volume", $("volume").value); };
$("device").onchange = () => {
  localStorage.setItem("outputDevice", $("device").value);
  applyOutput();
};
$("version-footer").ondblclick = () => show("credits", true);
$("credits-close").onclick = () => { show("credits", false); show("changelog", false); };
$("changelog-btn").onclick = () => $("changelog").classList.toggle("hidden");
$("login-btn").onclick = () => show("login", true);
$("login-close").onclick = () => show("login", false);
$("login-save").onclick = async () => {
  try {
    const result = await window.wao.invoke("login", { stationId: current.id, email: $("email").value, password: $("password").value });
    $("greeting").textContent = result.name ? ("Hallo " + result.name) : "";
    if (current && current.accent) $("greeting").style.color = current.accent;
    show("login", false);
  } catch (err) {
    alert(err.message || "Anmeldung fehlgeschlagen.");
  }
};
$("wish-btn").onclick = () => show("wish", true);
$("wish-close").onclick = () => show("wish", false);
$("wish-send").onclick = async () => {
  try {
    const message = await window.wao.invoke("wish", {
      stationId: current.id,
      artist: $("wish-artist").value,
      track: $("wish-track").value,
      message: $("wish-message").value
    });
    alert(message);
    show("wish", false);
  } catch (err) {
    alert(err.message || "Senden fehlgeschlagen.");
  }
};

const savedVolume = localStorage.getItem("volume");
if (savedVolume) $("volume").value = savedVolume;
boot();
