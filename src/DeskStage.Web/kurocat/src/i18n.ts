// Stub (see ../PATCHES.md): the upstream Chinese and English catalogs are replaced by Vietnamese.
const VIETNAMESE: Record<string, string> = {
  'privacy.keys_hidden': 'Đã ẩn phím',
  'privacy.keys_hidden_dafeiyu': 'Đã ẩn phím',
};

export function t(key: string): string {
  return VIETNAMESE[key] ?? '';
}
