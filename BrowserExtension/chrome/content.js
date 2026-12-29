(function () {
  // FORCE CLEANUP: If the extension was reloaded, the old DOM elements might still be stuck on the page.
  // Destroy them so the old orphaned script can't trigger annoying alerts!
  const oldOverlay = document.getElementById('hydrate-me-overlay');
  if (oldOverlay && oldOverlay.parentNode) {
    oldOverlay.parentNode.removeChild(oldOverlay);
  }

  if (window.hydrateMeLoaded) return;
  window.hydrateMeLoaded = true;

  let overlayElement = null;
  let autoDismissTimeout = null;
  let pngAnimationInterval = null;

  chrome.runtime.onMessage.addListener((request, sender, sendResponse) => {
    if (request.action === "show_overlay") {
      showOverlay();
    } else if (request.action === "hide_overlay") {
      dismissOverlayLocalOnly();
    }
  });

  // Automatically show overlay on newly opened tabs if a reminder is currently active!
  chrome.storage.local.get(['isOverlayActive'], (data) => {
    if (data.isOverlayActive) {
      showOverlay();
    }
  });

  function showOverlay() {
    if (document.getElementById('hydrate-me-overlay')) return;

    chrome.storage.local.get(['animationSelection'], (data) => {

      overlayElement = document.createElement('div');
      overlayElement.id = 'hydrate-me-overlay';

      overlayElement.innerHTML = `
        <div class="hydrate-me-media">
          <video id="hydrate-me-video" autoplay loop muted playsinline style="opacity: 0; position: absolute; width: 1px; height: 1px; pointer-events: none; z-index: -1;"></video>
          <canvas id="hydrate-me-canvas"></canvas>
        </div>
        <div class="hydrate-me-action-popup">
          <button id="hydrate-me-unmute-btn" class="hydrate-me-btn primary" style="display: none; background: #e74c3c;">
            <span class="icon">🔊</span> Unmute Reminder
          </button>
          <button id="hydrate-me-drank-btn" class="hydrate-me-btn primary">
            <span class="icon">🥛</span> I Drank Water
          </button>
          <button id="hydrate-me-snooze-btn" class="hydrate-me-btn secondary">
            <span class="icon">⏰</span> Snooze 5 Min
          </button>
        </div>
        <audio id="hydrate-me-audio" src="${chrome.runtime.getURL('assets/droplet-sound.mp3')}" loop></audio>
      `;

      chrome.storage.local.get(['muteSound', 'audioVolume'], (settings) => {
        if (!settings.muteSound) {
          const audioEl = overlayElement.querySelector('#hydrate-me-audio');
          const unmuteBtn = overlayElement.querySelector('#hydrate-me-unmute-btn');
          
          if (settings.audioVolume !== undefined) {
            audioEl.volume = settings.audioVolume / 100;
          }
          
          const playPromise = audioEl.play();
          if (playPromise !== undefined) {
            playPromise.catch(error => {
              console.log("Autoplay blocked by Chrome. Showing unmute button.");
              unmuteBtn.style.display = 'inline-block';
              
              unmuteBtn.addEventListener('click', (e) => {
                e.preventDefault();
                e.stopPropagation();
                audioEl.play().catch(()=>{});
                unmuteBtn.style.display = 'none';
              });
            });
          }
        }
      });



      let targetContainer = document.fullscreenElement || document.body;
      if (targetContainer.tagName.toLowerCase() === 'video' || targetContainer.tagName.toLowerCase() === 'iframe') {
        targetContainer = targetContainer.parentNode || document.body;
      }
      targetContainer.appendChild(overlayElement);

      const video = document.getElementById('hydrate-me-video');
      const canvas = document.getElementById('hydrate-me-canvas');
      const ctx = canvas.getContext('2d', { willReadFrequently: true });

      const videoFileName = data.animationSelection || 'Video Project 1.mp4';

      // Fetch video as blob to bypass cross-origin canvas security blocks!
      fetch(chrome.runtime.getURL(`assets/${videoFileName}`))
        .then(response => response.blob())
        .then(blob => {
          video.src = URL.createObjectURL(blob);
          video.play().catch(e => console.log("Video auto-play blocked:", e));
        })
        .catch(err => console.error("Could not load video blob", err));

      canvas.width = window.innerWidth;
      canvas.height = window.innerHeight;

      function processFrame() {
        if (!video.paused && !video.ended && video.videoWidth > 0) {
          let sx = 5;
          let sy = 5;
          let sw = video.videoWidth - 10;
          let sh = video.videoHeight - 10;

          if (videoFileName === 'Video Project 1.mp4') {
            sy = Math.floor(video.videoHeight * 0.12);
            sh = Math.floor(video.videoHeight * 0.73);
          }

          const videoRatio = sw / sh;
          const canvasRatio = canvas.width / canvas.height;
          let drawWidth, drawHeight, startX, startY;

          let ZOOM_FACTOR = 1.7;
          if (videoFileName !== 'Video Project 1.mp4') {
            ZOOM_FACTOR = 1.15;
          }

          if (videoRatio > canvasRatio) {
            drawWidth = Math.floor(canvas.width * ZOOM_FACTOR);
            drawHeight = Math.floor((canvas.width / videoRatio) * ZOOM_FACTOR);
            startX = Math.floor((canvas.width - drawWidth) / 2);
            startY = Math.floor((canvas.height - drawHeight) / 2);
          } else {
            drawHeight = Math.floor(canvas.height * ZOOM_FACTOR);
            drawWidth = Math.floor((canvas.height * videoRatio) * ZOOM_FACTOR);
            startX = Math.floor((canvas.width - drawWidth) / 2);
            startY = Math.floor((canvas.height - drawHeight) / 2);
          }

          ctx.clearRect(0, 0, canvas.width, canvas.height);

          ctx.drawImage(
            video,
            sx, sy, sw, sh,
            startX, startY, drawWidth, drawHeight
          );

          const processX = Math.max(0, startX);
          const processY = Math.max(0, startY);
          const processW = Math.floor(Math.min(canvas.width, startX + drawWidth) - processX);
          const processH = Math.floor(Math.min(canvas.height, startY + drawHeight) - processY);

          try {
            if (processW > 0 && processH > 0) {
              const frame = ctx.getImageData(processX, processY, processW, processH);
              const data = frame.data;
              const trueWidth = frame.width;
              const trueHeight = frame.height;

              for (let i = 0; i < data.length; i += 4) {
                const r = data[i];
                const g = data[i + 1];
                const b = data[i + 2];

                const pixelIndex = i / 4;
                const x = pixelIndex % trueWidth;
                const y = Math.floor(pixelIndex / trueWidth);

                // Removed manual black-eraser loop because we now crop the source video directly

                // General Green Screen Chroma-Keying
                if (g > r * 1.05 && g > b * 1.05) {
                  let maxOther = Math.max(r, b);
                  let greenDiff = g - maxOther;

                  if (greenDiff > 18) {
                    data[i + 3] = 0;
                  } else if (greenDiff > 3) {
                    let alphaPercent = 1 - ((greenDiff - 3) / 15);
                    data[i + 3] = Math.floor(255 * alphaPercent);
                    data[i + 1] = maxOther;
                  }
                }
              }
              ctx.putImageData(frame, processX, processY);
            }
          } catch (e) {
            console.log("Canvas chromakey blocked", e);
          }
        }
        pngAnimationInterval = requestAnimationFrame(processFrame);
      }

      video.addEventListener('play', () => {
        processFrame();
      });

      autoDismissTimeout = setTimeout(() => {
        dismissOverlay("reset_timer");
      }, 120000);

      overlayElement.querySelector('#hydrate-me-drank-btn').addEventListener('click', (e) => {
        e.preventDefault();
        e.stopPropagation();
        console.log("[HydrateMe] 'I Drank Water' button clicked!");
        dismissOverlay("drank_water");
      });

      overlayElement.querySelector('#hydrate-me-snooze-btn').addEventListener('click', (e) => {
        e.preventDefault();
        e.stopPropagation();
        console.log("[HydrateMe] 'Snooze' button clicked!");
        dismissOverlay("snooze");
      });
    });
  }

  function dismissOverlayLocalOnly() {
    if (autoDismissTimeout) clearTimeout(autoDismissTimeout);
    if (pngAnimationInterval) cancelAnimationFrame(pngAnimationInterval);

    if (overlayElement) {
      overlayElement.classList.add('fade-out');

      const video = overlayElement.querySelector('video');
      if (video) video.pause();

      const audio = overlayElement.querySelector('audio');
      if (audio) {
        audio.pause();
        audio.src = '';
      }



      setTimeout(() => {
        if (overlayElement && overlayElement.parentNode) {
          overlayElement.parentNode.removeChild(overlayElement);
        }
        overlayElement = null;
      }, 500);
    }
  }

  async function dismissOverlay(action) {
    console.log(`[HydrateMe] Dispatching action: ${action}`);
    dismissOverlayLocalOnly();

    for (let i = 0; i < 3; i++) {
      try {
        await chrome.runtime.sendMessage({ action: action });
        console.log(`[HydrateMe] Action ${action} sent successfully.`);
        return;
      } catch (e) {
        console.error(`[HydrateMe] Attempt ${i + 1} failed:`, e);
        if (e.message && e.message.toLowerCase().includes("extension context invalidated")) {
          // Extension was updated. The script is orphaned. Fail silently to not annoy the user.
          return;
        }
        // Wait 500ms and try again to let the background service worker wake up
        await new Promise(res => setTimeout(res, 500));
      }
    }
  }
})();
