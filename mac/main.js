const { app, BrowserWindow, ipcMain, shell } = require("electron");
const path = require("path");
const fs = require("fs");

const STATIONS = {
  "technobase.fm": { id: "technobase.fm", name: "TechnoBase.FM", host: "www.technobase.fm", stream: "https://listen.technobase.fm/tunein-mp3", logo: "logo-technobase.fm.png", hint: "HandsUp / Dance / Hypertechno", accent: "#ffc600" },
  "housetime.fm": { id: "housetime.fm", name: "HouseTime.FM", host: "www.housetime.fm", stream: "https://listen.housetime.fm/tunein-mp3", logo: "logo-housetime.fm.png", hint: "EDM / Bigroom / House", accent: "#ec19cc" },
  "hardbase.fm": { id: "hardbase.fm", name: "HardBase.FM", host: "www.hardbase.fm", stream: "https://listen.hardbase.fm/tunein-mp3", logo: "logo-hardbase.fm.png", hint: "Euphoric / Raw / Early", accent: "#2a83fd" },
  "trancebase.fm": { id: "trancebase.fm", name: "TranceBase.FM", host: "www.trancebase.fm", stream: "https://listen.trancebase.fm/tunein-mp3", logo: "logo-trancebase.fm.png", hint: "Uplifting / Progressive / Hard Trance", accent: "#20d617" }
};

const sessions = {};

function cookieHeader(stationId) {
  const jar = sessions[stationId] && sessions[stationId].cookies;
  if (!jar) return "";
  return Object.entries(jar).map(([key, value]) => key + "=" + value).join("; ");
}

function storeCookies(stationId, response) {
  if (!sessions[stationId]) sessions[stationId] = { cookies: {}, loggedIn: false, name: "" };
  const raw = response.headers.getSetCookie ? response.headers.getSetCookie() : [];
  for (const line of raw) {
    const pair = line.split(";")[0];
    const split = pair.indexOf("=");
    if (split > 0) sessions[stationId].cookies[pair.slice(0, split)] = pair.slice(split + 1);
  }
}

async function request(stationId, url, options = {}) {
  const headers = Object.assign({ "User-Agent": "WeAreOne-Player/1.0.3" }, options.headers || {});
  const cookie = cookieHeader(stationId);
  if (cookie) headers.Cookie = cookie;
  const response = await fetch(url, Object.assign({}, options, { headers, redirect: "follow" }));
  storeCookies(stationId, response);
  return response;
}

function csrf(html) {
  const json = /"csrf\.token"\s*:\s*"([a-f0-9]{32})"/i.exec(html || "");
  if (json) return json[1];
  const hidden = /<input[^>]*type="hidden"[^>]*name="([a-f0-9]{32})"[^>]*value="1"/i.exec(html || "");
  return hidden ? hidden[1] : "";
}

function loggedIn(html) {
  return /greet-wishlist-form|task=user\.logout|Abmelden/i.test(html || "");
}

function text(value) {
  return String(value || "").replace(/<[^>]+>/g, " ").replace(/\s+/g, " ").trim();
}

function absolute(station, url) {
  if (!url) return "";
  if (url.indexOf("http") === 0) return url;
  return "https://" + station.host + (url.charAt(0) === "/" ? url : "/" + url);
}

async function snapshot(stationId) {
  const station = STATIONS[stationId];
  const base = "https://" + station.host;
  const [play, schedule, tracks] = await Promise.all([
    request(stationId, base + "/index.php?option=com_broadcast&task=current.playhistory&format=json&station=" + encodeURIComponent(station.id), { headers: { Accept: "application/json" } }).then((res) => res.json()),
    request(stationId, base + "/sendeplan?format=json", { headers: { Accept: "application/json" } }).then((res) => res.json()),
    request(stationId, base + "/trackliste?format=json", { headers: { Accept: "application/json" } }).then((res) => res.json())
  ]);

  const playData = play.data || {};
  const live = playData.liveBroadcast || {};
  const items = (((schedule.data || {}).items) || []);
  const now = Date.now();
  let current = null;
  let next = null;
  for (const item of items) {
    const start = Date.parse(item.startDate);
    const end = Date.parse(item.endDate);
    if (!Number.isFinite(start) || !Number.isFinite(end)) continue;
    if (now >= start && now < end) current = item;
    if (!next && start > now) next = item;
  }

  const trackItems = (((tracks.data || {}).items) || []);
  const recent = trackItems.slice(0, 5).map((item) => ({
    artist: text(item.artist || (item.track && item.track.artist) || ""),
    title: text(item.title || (item.track && item.track.title) || item.name || "")
  }));

  const coverItem = trackItems[0] || {};
  const cover = absolute(station, (coverItem.image && (coverItem.image.path || coverItem.image)) || coverItem.cover || "") || (base + "/images/site/weareone_fire_220_220.jpg");
  const djName = text(live.nickName || (current && current.dj && current.dj.title) || "");
  const showName = text(live.showName || (current && current.title) || "");
  const genre = text(current && current.category && current.category.title);
  const djImage = absolute(station, live.imageSrc || "");

  return {
    status: live.onAir && djName ? "Live on Air" : "Playlist",
    djName,
    showName,
    genre,
    djImage,
    artist: text(playData.artist),
    title: text(playData.title),
    remix: text(playData.remix),
    cover,
    recent,
    next: next ? {
      djName: text(next.dj && next.dj.title),
      showName: text(next.title),
      start: next.startDate,
      end: next.endDate
    } : null
  };
}

function createWindow() {
  const win = new BrowserWindow({
    width: 1040,
    height: 840,
    minWidth: 980,
    minHeight: 820,
    backgroundColor: "#0c0c10",
    title: "ChoiceX - We aRe oNe - Player",
    webPreferences: {
      preload: path.join(__dirname, "preload.js"),
      contextIsolation: true,
      nodeIntegration: false
    }
  });
  win.setMenuBarVisibility(false);
  win.loadFile(path.join(__dirname, "renderer", "index.html"));
}

app.whenReady().then(() => {
  ipcMain.handle("stations", () => Object.values(STATIONS));
  ipcMain.handle("snapshot", (_event, stationId) => snapshot(stationId));
  ipcMain.handle("asset", (_event, name) => path.join(__dirname, "assets", name).replace(/\\/g, "/"));
  ipcMain.handle("open", (_event, url) => shell.openExternal(url));
  ipcMain.handle("login", async (_event, payload) => {
    let displayName = payload.email;
    let loggedInAnywhere = false;
    for (const station of Object.values(STATIONS)) {
      sessions[station.id] = { cookies: {}, loggedIn: false, name: "" };
      const loginHtml = await (await request(station.id, "https://" + station.host + "/login")).text();
      const token = csrf(loginHtml);
      if (!token) continue;
      const body = new URLSearchParams({
        username: payload.email,
        password: payload.password,
        option: "com_users",
        task: "user.login",
        return: Buffer.from("index.php").toString("base64"),
        remember: "yes"
      });
      body.set(token, "1");
      const result = await request(station.id, "https://" + station.host + "/login", {
        method: "POST",
        headers: { "Content-Type": "application/x-www-form-urlencoded" },
        body
      });
      let html = await result.text();
      if (!loggedIn(html)) {
        html = await (await request(station.id, "https://" + station.host + "/")).text();
      }
      if (!loggedIn(html)) continue;
      sessions[station.id].loggedIn = true;
      const nick = /class="[^"]*dj-profile-link[^"]*"[^>]*>([^<]+)</i.exec(html);
      sessions[station.id].name = nick ? text(nick[1]) : payload.email;
      displayName = sessions[station.id].name;
      loggedInAnywhere = true;
    }
    if (!loggedInAnywhere) throw new Error("Anmeldung fehlgeschlagen. Bitte E-Mail und Passwort prüfen.");
    return { name: displayName };
  });
  ipcMain.handle("wish", async (_event, payload) => {
    const station = STATIONS[payload.stationId];
    const session = sessions[payload.stationId];
    if (!session || !session.loggedIn) throw new Error("Bitte zuerst mit deinen WAO-Daten anmelden.");
    let html = await (await request(payload.stationId, "https://" + station.host + "/")).text();
    if (!/greet-wishlist-form/i.test(html)) {
      html = await (await request(payload.stationId, "https://" + station.host + "/grusswunsch")).text();
    }
    const form = /<form[^>]*id="greet-wishlist-form"[^>]*>[\s\S]*?<\/form>/i.exec(html);
    if (!form) throw new Error("Die Gruß- und Wunschbox ist gerade nicht verfügbar.");
    const actionMatch = /data-action="([^"]+)"|action="([^"]+)"/i.exec(form[0]);
    let action = (actionMatch && (actionMatch[1] || actionMatch[2])) || "/grusswunsch";
    if (action.indexOf("http") !== 0) action = "https://" + station.host + (action.charAt(0) === "/" ? action : "/" + action);
    action += action.indexOf("?") >= 0 ? "&format=json" : "?format=json";
    const fields = new URLSearchParams();
    const inputs = form[0].match(/<(input|textarea|select)\b[^>]*>/gi) || [];
    for (const tag of inputs) {
      const name = /name="([^"]+)"/i.exec(tag);
      if (!name) continue;
      const value = /value="([^"]*)"/i.exec(tag);
      fields.set(name[1].replace(/^.*?zform/, "zform"), value ? value[1] : "");
    }
    fields.set("zform[dj]", payload.artist || "");
    fields.set("zform[releasetrack]", payload.track || "");
    fields.set("zform[text]", payload.message || "");
    fields.set("zform[station]", station.id);
    const token = csrf(html);
    if (token) fields.set(token, "1");
    const response = await request(payload.stationId, action, {
      method: "POST",
      headers: { "Content-Type": "application/x-www-form-urlencoded" },
      body: fields
    });
    const body = await response.text();
    try {
      const json = JSON.parse(body);
      const messages = json.messages || {};
      const first = (messages.message || messages.error || messages.warning || [])[0];
      return first || "Dein Gruß oder Wunsch wurde gesendet.";
    } catch (err) {
      return "Dein Gruß oder Wunsch wurde gesendet.";
    }
  });
  ipcMain.handle("update", async () => {
    const config = JSON.parse(fs.readFileSync(path.join(__dirname, "update-config.json"), "utf8"));
    if (!config.Owner || !config.Repo) return null;
    const response = await fetch("https://api.github.com/repos/" + config.Owner + "/" + config.Repo + "/releases/latest", {
      headers: { "User-Agent": "WeAreOne-Player/1.0.3", Accept: "application/vnd.github+json" }
    });
    if (!response.ok) return null;
    const release = await response.json();
    const latest = String(release.tag_name || "").replace(/^v/i, "");
    if (!latest || latest === app.getVersion()) return null;
    const arch = process.arch === "arm64" ? "arm64" : "x64";
    const assets = release.assets || [];
    const asset = assets.find((item) => item.name.includes("mac-" + arch) && /\.dmg$/i.test(item.name))
      || assets.find((item) => /\.dmg$/i.test(item.name));
    return asset ? { version: latest, url: asset.browser_download_url } : { version: latest, url: release.html_url };
  });
  createWindow();
});

app.on("window-all-closed", () => app.quit());
