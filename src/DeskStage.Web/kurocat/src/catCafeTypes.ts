export type CafeDrinkId =
  | 'paw_latte'
  | 'strawberry_cloud'
  | 'kuro_matcha'
  | 'morning_iced'
  | 'caramel_cocoa'
  | 'osmanthus_oat'
  | 'sea_salt_cold'
  | 'peach_fizz'
  | 'coconut_latte'
  | 'tiramisu_mocha'
  | 'boba_milk'
  | 'midnight_special';

export type CafeBrewPhase = 'grinding' | 'pouring' | 'frothing' | 'serving' | 'waiting' | 'sipping';

export type CafeLatteArtStyle = 'paw' | 'kurocat' | 'heart' | 'tulip' | 'moon';

export type CafeAmbientMode = 'off' | 'rain' | 'purr' | 'fire';

export interface CafeDrinkSpec {
  id: CafeDrinkId;
  name: string;
  note: string;
  liquidHex: string;
  foamHex: string;
  accentHex: string;
  rarity: 'common' | 'rare' | 'secret';
  latteArt?: CafeLatteArtStyle;
  latteArtName?: string;
}

export const CAFE_DRINKS: readonly CafeDrinkSpec[] = [
  {
    id: 'paw_latte',
    name: 'Latte chân mèo',
    note: 'Sữa béo mịn, in bàn chân mèo trên lớp bọt',
    liquidHex: '#b37142',
    foamHex: '#fff5e6',
    accentHex: '#e8a264',
    rarity: 'common',
    latteArt: 'paw',
    latteArtName: 'bàn chân mèo',
  },
  {
    id: 'strawberry_cloud',
    name: 'Dâu kem mây',
    note: 'Dâu tươi chua ngọt, phủ lớp kem sữa bồng bềnh',
    liquidHex: '#f287a4',
    foamHex: '#fff6f9',
    accentHex: '#fb7185',
    rarity: 'common',
    latteArt: 'heart',
    latteArtName: 'tim đôi',
  },
  {
    id: 'kuro_matcha',
    name: 'Matcha mèo mun',
    note: 'Matcha Uji đắng nhẹ, hậu ngọt, pha sữa yến mạch',
    liquidHex: '#6da665',
    foamHex: '#f4fced',
    accentHex: '#84cc16',
    rarity: 'common',
    latteArt: 'kurocat',
    latteArtName: 'mèo mun',
  },
  {
    id: 'morning_iced',
    name: 'Americano đá đầu ngày',
    note: 'Đắng đậm tỉnh người, uống xong là vào việc',
    liquidHex: '#593722',
    foamHex: '#d8b494',
    accentHex: '#d97706',
    rarity: 'common',
  },
  {
    id: 'caramel_cocoa',
    name: 'Cacao nóng caramel',
    note: 'Ngọt ấm, hợp tối se lạnh cuộn mình trên ghế',
    liquidHex: '#6e3d26',
    foamHex: '#fcebd6',
    accentHex: '#f59e0b',
    rarity: 'common',
  },
  {
    id: 'osmanthus_oat',
    name: 'Latte yến mạch hoa mộc',
    note: 'Thơm mật hoa mộc, sữa yến mạch mượt',
    liquidHex: '#c98c4b',
    foamHex: '#fff8e6',
    accentHex: '#fbbf24',
    rarity: 'common',
    latteArt: 'tulip',
    latteArtName: 'hoa tulip',
  },
  {
    id: 'sea_salt_cold',
    name: 'Cold brew kem muối',
    note: 'Lớp kem phô mai mằn mặn trên cà phê ủ lạnh',
    liquidHex: '#664533',
    foamHex: '#e6f4ff',
    accentHex: '#38bdf8',
    rarity: 'rare',
  },
  {
    id: 'peach_fizz',
    name: 'Soda đào ô long',
    note: 'Trà ô long đào sủi ga, mát rượi',
    liquidHex: '#f7a283',
    foamHex: '#fff5ef',
    accentHex: '#fb923c',
    rarity: 'rare',
  },
  {
    id: 'coconut_latte',
    name: 'Latte dừa đá',
    note: 'Sữa dừa béo thơm, ngọt thanh',
    liquidHex: '#a87650',
    foamHex: '#ffffff',
    accentHex: '#eab308',
    rarity: 'rare',
  },
  {
    id: 'tiramisu_mocha',
    name: 'Mocha tiramisu',
    note: 'Kem mascarpone rắc đầy bột cacao',
    liquidHex: '#7d4b31',
    foamHex: '#faedd9',
    accentHex: '#c084fc',
    rarity: 'rare',
  },
  {
    id: 'boba_milk',
    name: 'Sữa tươi trân châu đường đen',
    note: 'Trân châu dẻo, sữa ấm thơm mùi đường đen',
    liquidHex: '#c88e58',
    foamHex: '#fff4e3',
    accentHex: '#f97316',
    rarity: 'rare',
  },
  {
    id: 'midnight_special',
    name: 'Đặc biệt đêm sao',
    note: 'Món bí mật chủ quán giấu cuối thực đơn',
    liquidHex: '#6c5699',
    foamHex: '#f5edff',
    accentHex: '#c6f432',
    rarity: 'secret',
    latteArt: 'moon',
    latteArtName: 'trăng khuyết',
  },
];

export function getCafeDrinkSpec(id: string | null | undefined): CafeDrinkSpec {
  for (const item of CAFE_DRINKS) {
    if (item.id === id) return item;
  }
  return CAFE_DRINKS[0];
}

export function todayCafeDateIso(): string {
  const d = new Date();
  const y = d.getFullYear();
  const m = String(d.getMonth() + 1).padStart(2, '0');
  const day = String(d.getDate()).padStart(2, '0');
  return `${y}-${m}-${day}`;
}

export interface CafeServedEntry {
  drinkId: CafeDrinkId;
  time: string;
}

export interface CafePersistedState {
  todayDate: string;
  todayCups: number;
  totalCups: number;
  selectedDrinkId: CafeDrinkId | 'auto';
  ambientMode: CafeAmbientMode;
  drinkCounts: Partial<Record<CafeDrinkId, number>>;
  todayLog: CafeServedEntry[];
  /** Up to 3 freshly brewed cups resting on the right side of the wooden counter, waiting to be clicked! */
  traySlots: Array<CafeDrinkId | null>;
}

export function createDefaultCafeState(): CafePersistedState {
  return {
    todayDate: todayCafeDateIso(),
    todayCups: 0,
    totalCups: 0,
    selectedDrinkId: 'auto',
    ambientMode: 'off',
    drinkCounts: {},
    todayLog: [],
    traySlots: [null, null, null],
  };
}

// Starts the counts of the day over once the local date has changed. True when it did.
export function rollCafeDay(state: CafePersistedState): boolean {
  const today = todayCafeDateIso();
  if (state.todayDate === today) return false;
  state.todayDate = today;
  state.todayCups = 0;
  state.todayLog = [];
  return true;
}

export interface CafeRuntimeSnapshot {
  active: boolean;
  phase: CafeBrewPhase;
  progress: number; // 0..1 overall cup progress
  currentDrink: CafeDrinkSpec;
  sippingDrink: CafeDrinkSpec | null;
  trayCount: number;
  todayCups: number;
  totalCups: number;
  unlockedCount: number;
  selectedDrinkId: CafeDrinkId | 'auto';
  ambientMode: CafeAmbientMode;
}
