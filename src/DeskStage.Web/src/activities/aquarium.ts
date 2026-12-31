import './aquarium.css';
import { createAquarium3D } from '../../kurocat/src/aquariumStudio/engine';
import { duplicateCount, tankSpecies, toSnapshot } from '../fishingState';
import type { SectionData } from '../progressSection';
import { add, addButton, TREATS } from './dom';

export interface TankHost {
  data(): SectionData;
  trade(): void;
  back(): void;
  exit(): void;
}

export interface Tank {
  update(): void;
  setPaused(paused: boolean): void;
  close(): void;
}

// The 3D tank, in place of the fishing scene. Throws when it cannot get a WebGL context.
export function openAquarium(container: HTMLElement, host: TankHost): Tank {
  const root = add(container, 'div', 'aquarium');
  const view = add(root, 'div', 'aquarium-view');
  // A new canvas each time: the context of the last one was given up with it.
  const canvas = add(view, 'canvas');
  const labels = add(view, 'div', 'aquarium-labels');
  const hint = add(view, 'div', 'aquarium-note');
  const card = add(view, 'div', 'aquarium-note aquarium-card');
  const bar = add(root, 'div', 'aquarium-bar');
  addButton(bar, 'Về câu cá', () => host.back());
  const treats = add(bar, 'span');
  const trade = addButton(bar, '', () => host.trade());
  addButton(bar, 'Đóng', () => host.exit());
  card.hidden = true;

  let cardEnd: ReturnType<typeof setTimeout> | undefined;
  const hideCard = () => {
    clearTimeout(cardEnd);
    card.hidden = true;
  };
  const engine = (() => {
    try {
      return createAquarium3D({
        canvas,
        labels,
        desktop: true,
        light: 'auto',
        onSelect: ({ name, bio }) => {
          hideCard();
          card.textContent = `${name}: ${bio}`;
          card.hidden = false;
          // Long enough to read one line.
          cardEnd = setTimeout(hideCard, 4500);
        },
        onMiss: hideCard,
        onContextLost: () => host.back(),
      });
    } catch (error) {
      root.remove();
      throw error;
    }
  })();
  engine.setShowLabels(true);

  const update = () => {
    const data = host.data();
    const species = tankSpecies(data);
    engine.syncFishList(species.map((speciesId) => ({ speciesId })));
    const { dexCounts, treatBag } = toSnapshot(data, 0);
    engine.setShowCrownDecor((dexCounts.crown > 0) || (dexCounts.diamond_crown > 0));
    hint.textContent = 'Bể còn trống. Cá bạn câu được sẽ bơi ở đây.';
    hint.hidden = species.length > 0;
    treats.textContent = TREATS.map(([flavor, name]) => `${name} ×${treatBag[flavor]}`).join(' · ');
    const duplicates = duplicateCount(data);
    trade.textContent = duplicates > 0 ? `Đổi ${duplicates} cá trùng lấy thức ăn` : 'Chưa có cá trùng';
    trade.disabled = duplicates === 0;
  };
  update();

  return {
    update,
    // Nothing is drawn while it is paused.
    setPaused: (paused) => engine.setVisible(!paused),
    close() {
      hideCard();
      engine.dispose();
      root.remove();
    },
  };
}
