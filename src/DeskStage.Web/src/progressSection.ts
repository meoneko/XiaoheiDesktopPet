export type SectionData = Record<string, unknown>;

// One section of the Progress Store: the host owns it, the page keeps the revision its saves are based on.
export function createProgressSection(
  host: { load(): void; save(revision: number, data: SectionData): void },
  adopt: (data: SectionData) => void,
) {
  let revision: number | undefined;
  let isSaving = false;
  let waiting: SectionData | undefined;

  const flush = () => {
    if (!isSaving && (revision !== undefined) && waiting) {
      isSaving = true;
      host.save(revision, waiting);
      waiting = undefined;
    }
  };

  return {
    load: () => host.load(),
    // Dropped before the first load: without a revision it could not say what it was based on.
    save(data: SectionData) {
      if (revision !== undefined) {
        waiting = data;
        flush();
      }
    },
    // The host's data wins over anything still waiting here.
    received(newRevision: number, data: SectionData) {
      revision = newRevision;
      waiting = undefined;
      adopt(data);
    },
    saved(newRevision: number, data: SectionData, isSaved: boolean) {
      isSaving = false;
      revision = newRevision;
      if (!isSaved) {
        waiting = undefined;
        adopt(data);
      }
      flush();
    },
  };
}
