let countdownInterval = null;

document.addEventListener('DOMContentLoaded', () => {
  const logo = document.getElementById('header-logo');
  if (logo) {
    logo.addEventListener('error', function() {
      this.style.display = 'none';
    });
  }

  chrome.storage.local.get(['interval', 'isActive', 'waterCount', 'lastCountDate', 'muteSound', 'animationSelection', 'audioVolume'], (data) => {
    
    const input = document.getElementById('interval-input');
    const unit = document.getElementById('interval-unit');
    
    if (data.interval) {
      if (data.interval < 1) {
        input.value = Math.round(data.interval * 60);
        unit.value = 'seconds';
      } else {
        input.value = data.interval;
        unit.value = 'minutes';
      }
    }
    
    const updateIntervalSetting = () => {
      let val = parseFloat(input.value);
      if (isNaN(val) || val <= 0) val = 1;
      
      let minutes = unit.value === 'seconds' ? val / 60 : val;
      if (minutes > 100) minutes = 100; // max 100 minutes
      
      chrome.runtime.sendMessage({ action: "update_interval", interval: minutes });
      updateCountdown();
    };

    input.addEventListener('change', updateIntervalSetting);
    unit.addEventListener('change', updateIntervalSetting);

    const volumeSlider = document.getElementById('volume-slider');
    const volumePercentage = document.getElementById('volume-percentage');
    const volumeMuteBtn = document.getElementById('volume-mute-btn');
    
    // Set initial mute icon state
    if (data.muteSound) {
      volumeMuteBtn.textContent = '🔇';
    }

    volumeMuteBtn.addEventListener('click', () => {
      chrome.storage.local.get(['muteSound'], (res) => {
        const isMuted = !res.muteSound;
        volumeMuteBtn.textContent = isMuted ? '🔇' : '🔊';
        chrome.storage.local.set({ muteSound: isMuted });
      });
    });
    
    if (data.audioVolume !== undefined) {
      volumeSlider.value = data.audioVolume;
      volumePercentage.textContent = `${data.audioVolume}%`;
    }

    volumeSlider.addEventListener('input', (e) => {
      const vol = e.target.value;
      volumePercentage.textContent = `${vol}%`;
      chrome.storage.local.set({ audioVolume: parseInt(vol) });
      
      // If user adjusts volume, automatically unmute
      chrome.storage.local.get(['muteSound'], (res) => {
        if (res.muteSound) {
          chrome.storage.local.set({ muteSound: false });
          volumeMuteBtn.textContent = '🔊';
        }
      });
    });

    const animationSelect = document.getElementById('animation-select');
    if (data.animationSelection) {
      animationSelect.value = data.animationSelection;
    }
    animationSelect.addEventListener('change', (e) => {
      chrome.storage.local.set({ animationSelection: e.target.value });
    });

    const toggleBtn = document.getElementById('toggle-session-btn');
    updateToggleBtnState(toggleBtn, data.isActive !== false);

    toggleBtn.addEventListener('click', () => {
      chrome.runtime.sendMessage({ action: "toggle_session" }, (response) => {
        if (response) {
          updateToggleBtnState(toggleBtn, response.isActive);
          updateCountdown();
        }
      });
    });

    const testBtn = document.getElementById('test-overlay-btn');
    testBtn.addEventListener('click', () => {
      chrome.runtime.sendMessage({ action: "test_overlay" }, () => {
        window.close();
      });
    });

    let count = data.waterCount || 0;
    const today = new Date().toDateString();
    if (data.lastCountDate !== today) count = 0;
    
    // NEW: Load Daily Goal
    let dailyGoal = data.dailyGoal || 8;
    const goalInput = document.getElementById('daily-goal-input');
    goalInput.value = dailyGoal;

    goalInput.addEventListener('change', (e) => {
      let val = parseInt(e.target.value);
      if (isNaN(val) || val <= 0) val = 1;
      chrome.storage.local.set({ dailyGoal: val });
      updateProgressRing(count, val);
    });

    document.getElementById('add-water-btn').addEventListener('click', () => {
      chrome.runtime.sendMessage({ action: "drank_water" });
      // The Desktop app will process it and send back the new count!
    });

    updateProgressRing(count, dailyGoal);
  });

  updateCountdown();
});

function updateProgressRing(count, goal) {
  document.getElementById('water-count-value').textContent = count;
  document.getElementById('water-goal-display').textContent = goal;
  
  const ring = document.getElementById('progress-ring');
  let percentage = Math.min(100, (count / goal) * 100);
  
  // Set conic gradient angle
  ring.style.background = `conic-gradient(#1976D2 0%, #1976D2 ${percentage}%, #333 ${percentage}%, #333 100%)`;
}

function updateToggleBtnState(btn, isActive) {
  if (isActive) {
    btn.textContent = 'Pause Session';
    btn.classList.remove('paused');
  } else {
    btn.textContent = 'Resume Session';
    btn.classList.add('paused');
  }
}

function updateCountdown() {
  if (countdownInterval) clearInterval(countdownInterval);
  
  chrome.storage.local.get(['isActive'], (data) => {
    const countdownEl = document.getElementById('countdown');
    
    if (data.isActive === false) {
      countdownEl.textContent = 'Paused';
      return;
    }

    countdownInterval = setInterval(() => {
      chrome.runtime.sendMessage({ action: "get_next_reminder" }, (response) => {
        if (response && response.next) {
          const now = Date.now();
          const diff = Math.max(0, response.next - now);
          
          if (diff === 0) {
            countdownEl.textContent = '00:00';
          } else {
            const minutes = Math.floor(diff / 60000);
            const seconds = Math.floor((diff % 60000) / 1000);
            countdownEl.textContent = `${minutes.toString().padStart(2, '0')}:${seconds.toString().padStart(2, '0')}`;
          }
          
          if (response.count !== undefined) {
             chrome.storage.local.get(['dailyGoal'], (res) => {
               updateProgressRing(response.count, res.dailyGoal || 8);
             });
          }
        } else {
          countdownEl.textContent = '--:--';
        }
      });
    }, 1000);
  });
}
