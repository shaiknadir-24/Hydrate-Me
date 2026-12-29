const audio = new Audio(chrome.runtime.getURL('assets/droplet-sound.mp3'));
audio.loop = true;
audio.play().catch(e => console.error('Offscreen audio play failed:', e));

chrome.runtime.onMessage.addListener((message) => {
  if (message.action === 'play_audio') {
    audio.currentTime = 0;
    audio.play().catch(e => console.error('Offscreen audio play failed:', e));
  }
});
