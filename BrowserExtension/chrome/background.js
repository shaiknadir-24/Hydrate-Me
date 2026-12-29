let nativePort = null;
let latestSync = { next: 0, count: 0 };
let reconnectTimer = null;
let reconnectDelayMs = 5000;
const MAX_RECONNECT_DELAY_MS = 5 * 60 * 1000; // 5 minutes max backoff

function scheduleReconnect() {
  if (reconnectTimer) return;
  const delay = reconnectDelayMs;
  reconnectDelayMs = Math.min(reconnectDelayMs * 2, MAX_RECONNECT_DELAY_MS);
  reconnectTimer = setTimeout(() => {
    reconnectTimer = null;
    connectToNativeHost();
  }, delay);
}

function connectToNativeHost() {
  if (nativePort) return;
  try {
    nativePort = chrome.runtime.connectNative("com.hydrateme.desktop");

    nativePort.onMessage.addListener(async (msg) => {
      if (msg.action === "sync_data") {
        reconnectDelayMs = 5000;
        latestSync.next = Date.now() + msg.next;
        latestSync.count = msg.count;
      }
    });

    nativePort.onDisconnect.addListener(() => {
      nativePort = null;
      scheduleReconnect();
    });
  } catch (e) {
    nativePort = null;
    scheduleReconnect();
  }
}

connectToNativeHost();

// Poll every 10s instead of 1s when connected (popup interpolates countdown locally)
setInterval(() => {
  if (nativePort) {
    try {
      nativePort.postMessage({ action: "ping" });
    } catch (e) {
      nativePort = null;
      scheduleReconnect();
    }
  }
}, 10000);

chrome.runtime.onMessage.addListener((message, sender, sendResponse) => {
  if (message.action === "get_next_reminder") {
    sendResponse(latestSync);
    return true;
  }
  
  if (message.action === "drank_water" || message.action === "snooze" || message.action === "toggle_session") {
    if (nativePort) nativePort.postMessage(message);
  }
});
