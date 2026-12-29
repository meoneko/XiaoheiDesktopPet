import './desk.css';
import { KuroCatEngine3D } from '../kurocat/src/catEngine3d';
import { DEFAULT_CAT_NAME_TAG } from '../kurocat/src/catNameTag';
import { findDeskCat } from './deskCats';
import { connectHostBridge } from './hostBridge';

declare global {
  interface Window {
    chrome: { webview: Parameters<typeof connectHostBridge>[0] };
  }
}

const engine = new KuroCatEngine3D(document.querySelector('canvas')!, { embedded: false });
engine.showKeyBubbles = false;
engine.setRenderStyle('3d');
engine.setPurrAllowed(false);
engine.setCollar('red');
engine.setKeyboardConfig('65', 'cat');
// Knitting keeps the cat awake, at many times the CPU of a sleeping one.
engine.setKnittingEnabled(false);
addEventListener('resize', () => engine.resize());

connectHostBridge(window.chrome.webview, {
  onSettings({ cat }) {
    const skin = findDeskCat(cat)!;
    engine.setCatSkin(skin);
    engine.setNameTag({ ...DEFAULT_CAT_NAME_TAG, enabled: true, name: skin.name, withBell: true });
    engine.resize();
    engine.start();
  },
});
