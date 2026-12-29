/**
 * AnimationController.js
 * A reusable state machine for the Hydrate Me desktop overlay animations.
 */
class AnimationController {
  constructor(canvasElement) {
    this.canvas = canvasElement;
    this.ctx = canvasElement ? canvasElement.getContext('2d') : null;
    
    // Core Animation States
    this.STATES = {
      IDLE: 'IDLE',
      WALK_IN: 'WALK_IN',
      REMINDER: 'REMINDER',
      DRINKING: 'DRINKING',
      SUCCESS: 'SUCCESS',
      WALK_OUT: 'WALK_OUT'
    };

    this.currentState = this.STATES.IDLE;
    this.animationFrameId = null;
    this.characterX = -500; // Start offscreen left
  }

  // Only start the heavy rendering loop when a reminder triggers
  startReminderFlow() {
    this.setState(this.STATES.WALK_IN);
    this.renderLoop();
  }

  setState(newState) {
    console.log(`[AnimationController] Transitioning to state: ${newState}`);
    this.currentState = newState;
    
    // State initialization logic
    switch(newState) {
      case this.STATES.WALK_IN:
        this.characterX = -300; // Reset position to walk in
        break;
      case this.STATES.DRINKING:
        // Switch to drinking sprite sheet or video time-frame
        setTimeout(() => this.setState(this.STATES.SUCCESS), 2000); // Drink for 2s
        break;
      case this.STATES.SUCCESS:
        // Switch to smiling sprite
        setTimeout(() => this.setState(this.STATES.WALK_OUT), 1500); // Smile for 1.5s
        break;
      case this.STATES.WALK_OUT:
        // Character leaves screen
        break;
      case this.STATES.IDLE:
        this.stopRendering(); // Save CPU power when idle
        break;
    }
  }

  handleUserClickedDrink() {
    if (this.currentState === this.STATES.REMINDER) {
      this.setState(this.STATES.DRINKING);
    }
  }

  // The main lightweight rendering loop
  renderLoop() {
    if (this.currentState === this.STATES.IDLE) return; // Halt CPU usage immediately
    
    if (this.ctx) {
      this.ctx.clearRect(0, 0, this.canvas.width, this.canvas.height);
      
      // Calculate physics/positioning based on state
      if (this.currentState === this.STATES.WALK_IN) {
        this.characterX += 10; // Move right
        if (this.characterX >= window.innerWidth / 2 - 150) {
          this.setState(this.STATES.REMINDER);
        }
      } else if (this.currentState === this.STATES.WALK_OUT) {
        this.characterX += 15; // Move offscreen right
        if (this.characterX > window.innerWidth + 300) {
          this.setState(this.STATES.IDLE);
          // Dispatch event to completely destroy the DOM overlay
          document.dispatchEvent(new CustomEvent('HydrateMeAnimationComplete'));
        }
      }

      // Draw the character (Placeholder rectangle logic until sprites are added)
      this.drawCharacter(this.characterX, window.innerHeight / 2 - 150);
    }

    this.animationFrameId = requestAnimationFrame(() => this.renderLoop());
  }

  drawCharacter(x, y) {
    if (!this.ctx) return;
    
    // This method will be expanded to draw the actual selected character (AquaBoy, AquaGirl, etc.)
    // based on the AppSettings
    this.ctx.fillStyle = this.getCharacterColorByState();
    this.ctx.fillRect(x, y, 300, 300);
  }

  getCharacterColorByState() {
    switch(this.currentState) {
      case this.STATES.WALK_IN: return '#2196F3'; // Blue walking
      case this.STATES.REMINDER: return '#FF9800'; // Orange waiting
      case this.STATES.DRINKING: return '#03A9F4'; // Light blue drinking
      case this.STATES.SUCCESS: return '#4CAF50'; // Green success smile
      case this.STATES.WALK_OUT: return '#9E9E9E'; // Gray leaving
      default: return 'transparent';
    }
  }

  stopRendering() {
    if (this.animationFrameId) {
      cancelAnimationFrame(this.animationFrameId);
      this.animationFrameId = null;
    }
  }
}

// Export for browser extension context
window.AnimationController = AnimationController;
