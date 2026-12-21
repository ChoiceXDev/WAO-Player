const { contextBridge, ipcRenderer } = require("electron");

contextBridge.exposeInMainWorld("wao", {
  invoke: (channel, payload) => ipcRenderer.invoke(channel, payload)
});
