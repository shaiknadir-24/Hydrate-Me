let nativePort = null;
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
    reconnectDelayMs = 5000;

    nativePort.onMessage.addListener(async (msg) => {
      if (msg.action === "sync_data") {
        // Connected and receiving valid messages; keep backoff reset
        reconnectDelayMs = 5000;
      }
      if (msg.action === "show_overlay") {
        await triggerOverlay();
      } else if (msg.action === "hide_overlay") {
        await hideOverlayInAllTabs();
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

chrome.runtime.onInstalled.addListener(async () => {
  connectToNativeHost();

  // Auto-inject content script into all tabs so user doesn't need to refresh pages
  const tabs = await chrome.tabs.query({ url: ["http://*/*", "https://*/*"] });
  for (const tab of tabs) {
    try {
      await chrome.scripting.executeScript({
        target: { tabId: tab.id },
        files: ["content.js"]
      });
      await chrome.scripting.insertCSS({
        target: { tabId: tab.id },
        files: ["content.css"]
      });
    } catch (e) {
      // Ignore restricted tabs
    }
  }
});

// Ensure connection when service worker wakes up
if (!nativePort) {
  connectToNativeHost();
}

async function triggerOverlay() {
  await chrome.storage.local.set({ isOverlayActive: true });
  const allTabs = await chrome.tabs.query({});
  let messageSent = false;
  
  for (const tab of allTabs) {
    try {
      await chrome.tabs.sendMessage(tab.id, { action: "show_overlay" });
      messageSent = true;
    } catch (e) {
      // Ignored - usually means the tab is a restricted page
    }
  }
  return messageSent;
}

async function hideOverlayInAllTabs() {
  await chrome.storage.local.set({ isOverlayActive: false });
  const allTabs = await chrome.tabs.query({});
  for (const tab of allTabs) {
    try {
      await chrome.tabs.sendMessage(tab.id, { action: "hide_overlay" });
    } catch (e) {}
  }
}

chrome.runtime.onMessage.addListener((message, sender, sendResponse) => {
  // Forward all actions to the Windows Desktop App (The Brain)
  if (message.action === "drank_water" || message.action === "snooze" || message.action === "toggle_session") {
    if (nativePort) {
      nativePort.postMessage(message);
    }
    hideOverlayInAllTabs();
  }
  
  if (message.action === "update_interval" || message.action === "reset_timer") {
    if (nativePort) {
      nativePort.postMessage(message);
    }
  }
  
  if (message.action === "test_overlay") {
    triggerOverlay().then(() => sendResponse({ success: true }));
    return true;
  }
});
