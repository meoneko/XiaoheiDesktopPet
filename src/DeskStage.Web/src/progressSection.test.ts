import { describe, expect, it } from 'vitest';
import { createProgressSection, type SectionData } from './progressSection';

function open() {
  const saves: [number, SectionData][] = [];
  const adopted: SectionData[] = [];
  const section = createProgressSection(
    { load: () => {}, save: (revision, data) => saves.push([revision, data]) },
    (data) => adopted.push(data),
  );
  return { section, saves, adopted };
}

describe('progress section', () => {
  it('saves nothing before the first load', () => {
    const { section, saves } = open();

    section.save({ n: 1 });
    section.received(0, {});

    expect(saves).toEqual([]);
  });

  it('has one save on the way and keeps only the newest of what waits', () => {
    const { section, saves, adopted } = open();
    section.received(3, {});

    section.save({ n: 1 });
    section.save({ n: 2 });
    section.save({ n: 3 });
    section.saved(4, { n: 1 }, true);

    expect(saves).toEqual([[3, { n: 1 }], [4, { n: 3 }]]);
    expect(adopted).toEqual([{}]);
  });

  it('takes the data of the host and drops what waits after a clear and after a refusal', () => {
    const { section, saves, adopted } = open();
    section.received(1, {});
    section.save({ n: 1 });
    section.save({ n: 2 });

    section.received(2, {});
    section.saved(2, {}, false);
    section.save({ n: 3 });

    expect(saves).toEqual([[1, { n: 1 }], [2, { n: 3 }]]);
    expect(adopted).toEqual([{}, {}, {}]);
  });
});
