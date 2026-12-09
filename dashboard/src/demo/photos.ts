// Freely licensed photos (Wikimedia Commons, CC BY / CC BY-SA). Credits are in the repository README.
//
// The JPEGs live in public/photos and are fetched by the browser as images, not parsed out of the
// JavaScript bundle: keeping them inline cost roughly 500 KB of base64 on every first load, on the
// critical path of a page that only needs a handful of them. Regenerate the files and this map from
// the base64 modules in this folder with `node scripts/extract-photos.mjs`.
const base = import.meta.env.BASE_URL

/** Photo galleries for the demo catalogue, keyed by product name (first image is the main one). */
export const photos: Record<string, string[]> = {
  'Wireless Mouse': [`${base}photos/wireless-mouse-1.jpg`],
  'Mechanical Keyboard': [`${base}photos/mechanical-keyboard-1.jpg`],
  '27-inch Monitor': [`${base}photos/27-inch-monitor-1.jpg`],
  'USB-C Hub': [`${base}photos/usb-c-hub-1.jpg`],
  'Foldable Laptop Stand': [`${base}photos/foldable-laptop-stand-1.jpg`, `${base}photos/foldable-laptop-stand-2.jpg`],
  'HD Webcam': [`${base}photos/hd-webcam-1.jpg`, `${base}photos/hd-webcam-2.jpg`, `${base}photos/hd-webcam-3.jpg`],
  'Wireless Headphones': [`${base}photos/wireless-headphones-1.jpg`],
  'Studio Headphones': [`${base}photos/studio-headphones-1.jpg`, `${base}photos/studio-headphones-2.jpg`],
  'Bluetooth Speaker': [`${base}photos/bluetooth-speaker-1.jpg`, `${base}photos/bluetooth-speaker-2.jpg`, `${base}photos/bluetooth-speaker-3.jpg`],
  'Wireless Earbuds': [`${base}photos/wireless-earbuds-1.jpg`, `${base}photos/wireless-earbuds-2.jpg`],
  'USB Microphone': [`${base}photos/usb-microphone-1.jpg`, `${base}photos/usb-microphone-2.jpg`, `${base}photos/usb-microphone-3.jpg`],
  'Desk Lamp': [`${base}photos/desk-lamp-1.jpg`],
  'Office Chair': [`${base}photos/office-chair-1.jpg`],
  'Game Controller': [`${base}photos/game-controller-1.jpg`, `${base}photos/game-controller-2.jpg`, `${base}photos/game-controller-3.jpg`],
  'Smartwatch': [`${base}photos/smartwatch-1.jpg`, `${base}photos/smartwatch-2.jpg`, `${base}photos/smartwatch-3.jpg`],
  'Fitness Band': [`${base}photos/fitness-band-1.jpg`],
}
