import { describe, expect, it, vi } from 'vitest';
import { openAquarium } from './aquarium';
import { fakeDocument, FakeElement } from './fakeDom';

const engine = {
  setShowLabels: vi.fn(),
  syncFishList: vi.fn(),
  setShowCrownDecor: vi.fn(),
  setVisible: vi.fn(),
  dispose: vi.fn(),
};

vi.mock('../../kurocat/src/aquariumStudio/engine', () => ({ createAquarium3D: () => engine }));

describe('aquarium', () => {
  it('shows one fish for each species caught, trades on request, and frees everything on close', () => {
    vi.stubGlobal('document', fakeDocument);
    const container = new FakeElement();
    const host = { data: () => ({ catches: { koi: 3, crown: 1 } }), trade: vi.fn(), back: vi.fn(), exit: vi.fn() };

    const tank = openAquarium(container as unknown as HTMLElement, host);
    container.find('Đổi 2 cá trùng lấy thức ăn')!.click();

    expect(engine.syncFishList).toHaveBeenLastCalledWith([{ speciesId: 'koi' }]);
    expect(engine.setShowCrownDecor).toHaveBeenLastCalledWith(true);
    expect(host.trade).toHaveBeenCalledOnce();

    tank.setPaused(true);
    expect(engine.setVisible).toHaveBeenLastCalledWith(false);
    tank.close();

    expect(engine.dispose).toHaveBeenCalledOnce();
    expect(container.children).toHaveLength(0);
  });
});
