/** Yangi kelgan xabar uchun qisqa ovozli signal. */
export function playNotificationSound() {
  try {
    const context = new AudioContext();
    const oscillator = context.createOscillator();
    const gain = context.createGain();
    oscillator.connect(gain);
    gain.connect(context.destination);
    oscillator.frequency.value = 800;
    gain.gain.value = 0.1;
    oscillator.start();
    oscillator.stop(context.currentTime + 0.15);
  } catch {
    // Brauzer ovozga ruxsat bermasa - signal shart emas
  }
}
