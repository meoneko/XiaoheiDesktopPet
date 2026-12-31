// PLACEHOLDER, replaced by ticket 33: no fishing here, only enough to prove open, resize, pause, resume and close.
import type { ActivityModule } from '../deskActivities';

const RUNNING = 'Câu cá (bản tạm)';
const PAUSED = 'Câu cá (bản tạm): đang tạm dừng';

export const size: ActivityModule['size'] = { width: 640, height: 520 };

export const open: ActivityModule['open'] = (container) => {
  const panel = document.createElement('div');
  panel.className = 'placeholder-activity';
  panel.textContent = RUNNING;
  container.append(panel);
  return {
    pause: () => {
      panel.textContent = PAUSED;
    },
    resume: () => {
      panel.textContent = RUNNING;
    },
    close: () => panel.remove(),
  };
};
