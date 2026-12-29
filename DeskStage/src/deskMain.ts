import './desk.css';
import { KuroCatEngine3D } from '../kurocat/src/catEngine3d';
import { DEFAULT_CAT_NAME_TAG } from '../kurocat/src/catNameTag';
import { AccessoryStage3D } from '../kurocat/src/wardrobeAccessories';
import { hitZone } from './deskHitTest';
import { connectHostBridge } from './hostBridge';

declare global {
  interface Window {
    chrome: { webview: Parameters<typeof connectHostBridge>[0] };
  }
}

const canvas = document.querySelector('canvas')!;
const engine = new KuroCatEngine3D(canvas, { embedded: false });
engine.showKeyBubbles = false;
engine.setRenderStyle('3d');
engine.setPurrAllowed(false);
engine.setKeyboardConfig('65', 'cat');
// Knitting keeps the cat awake, at many times the CPU of a sleeping one.
engine.setKnittingEnabled(false);
addEventListener('resize', () => engine.resize());

const wardrobe = new AccessoryStage3D(engine);
let isShown = false;
const zoneAt = (x: number, y: number) => (isShown ? hitZone(engine.hitTargets, x, y) : 'none');

const bridge = connectHostBridge(window.chrome.webview, {
  onSettings({ cat, loadout }) {
    engine.setCatSkin(cat);
    wardrobe.apply(loadout);
    // The wardrobe takes the collar off; the bell stays unless something else is worn at the neck.
    engine.setCollar(loadout.neck ? 'none' : 'red');
    engine.setNameTag({ ...DEFAULT_CAT_NAME_TAG, enabled: true, name: cat.name, withBell: true });
    engine.resize();
    engine.start();
    isShown = true;
  },
  onHitTest(x, y) {
    const zone = zoneAt(x, y);
    // A drag region moves the window and gets no click, so it is one only while the cursor is over the desk.
    document.body.classList.toggle('draggable', zone === 'desk');
    return zone;
  },
});

canvas.addEventListener('pointerdown', (event) => {
  if ((event.button !== 0) || (zoneAt(event.clientX / innerWidth, event.clientY / innerHeight) !== 'cat')) {
    return;
  }
  // The paws are not among the parts the engine knows as the cat.
  if (!engine.onCatTapAtClientPoint(event.clientX, event.clientY)) {
    engine.applyRemoteTap('body');
  }
  bridge.catPetted();
});
addEventListener('contextmenu', (event) => {
  event.preventDefault();
  bridge.menuRequested();
});
