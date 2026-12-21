const audio = document.getElementById("audio");
let stations = [];
let current = null;
let refreshTimer = null;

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
  select.innerHTML = "";
  devices.filter((item) => item.kind === "audiooutput").forEach((item) => {
    const option = document.createElement("option");
    option.value = item.deviceId;
    option.textContent = item.label || "Ausgabegerät";
    select.appendChild(option);
  });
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
    $("dj-name").textContent = data.djName || "-";
    $("show-name").textContent = data.showName || "-";
    $("genre").textContent = data.genre || "-";
    $("track-artist").textContent = data.artist || "-";
    $("track-title").textContent = data.remix ? data.title + " (" + data.remix + ")" : (data.title || "-");
    if (data.cover) $("cover").src = data.cover;
    if (data.djImage) $("dj-image").src = data.djImage;
    if (data.next) {
      const start = new Date(data.next.start);
      const end = new Date(data.next.end);
      $("next-time").textContent = start.toLocaleTimeString("de-DE", { hour: "2-digit", minute: "2-digit" }) + " - " + end.toLocaleTimeString("de-DE", { hour: "2-digit", minute: "2-digit" });
      $("next-dj").textContent = data.next.djName || "-";
      $("next-show").textContent = data.next.showName || "-";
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
  $("greeting").textContent = station.name;
  audio.src = station.stream;
  audio.volume = Number($("volume").value) / 100;
  await applyOutput();
  try { await audio.play(); $("play-btn").textContent = "Pause"; } catch (err) { $("play-btn").textContent = "Play"; }
  await refresh();
  clearInterval(refreshTimer);
  refreshTimer = setInterval(refresh, 15000);
}

async function boot() {
  stations = await window.wao.invoke("stations");
  $("header-logo").src = await asset("wao-player-logo.png");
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
$("device").onchange = applyOutput;
$("version-footer").ondblclick = () => show("credits", true);
$("credits-close").onclick = () => { show("credits", false); show("changelog", false); };
$("changelog-btn").onclick = () => $("changelog").classList.toggle("hidden");
$("login-btn").onclick = () => show("login", true);
$("login-close").onclick = () => show("login", false);
$("login-save").onclick = async () => {
  try {
    const result = await window.wao.invoke("login", { stationId: current.id, email: $("email").value, password: $("password").value });
    $("greeting").textContent = "Hallo " + result.name;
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
