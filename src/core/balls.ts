export type BallPattern = 'panels' | 'stripes' | 'spots' | 'swirl';
export interface BallSkin {
  id: string; name: string; price: number; primary: string; secondary: string; pattern: BallPattern; glow?: boolean;
}

export const BallCatalog = {
  defaultId: 'classic',
  all: [
    { id: 'classic', name: 'Classic', price: 0, primary: '#F4F6F0', secondary: '#1B1F3B', pattern: 'panels' },
    { id: 'midnight', name: 'Midnight', price: 150, primary: '#1B1F3B', secondary: '#4C7DFF', pattern: 'panels' },
    { id: 'sunset', name: 'Sunset', price: 300, primary: '#FF8A3D', secondary: '#FFD23F', pattern: 'stripes' },
    { id: 'watermelon', name: 'Watermelon', price: 500, primary: '#2F8A3E', secondary: '#9BE07A', pattern: 'stripes' },
    { id: 'ice', name: 'Ice', price: 800, primary: '#E3F5FF', secondary: '#6FC8FF', pattern: 'spots' },
    { id: 'lava', name: 'Lava', price: 1200, primary: '#2A0E08', secondary: '#FF6B2C', pattern: 'swirl', glow: true },
    { id: 'gold', name: 'Gold', price: 2000, primary: '#FFD23F', secondary: '#FFF2B0', pattern: 'panels', glow: true },
    { id: 'galaxy', name: 'Galaxy', price: 3000, primary: '#1A1240', secondary: '#B57BFF', pattern: 'spots', glow: true },
  ] as BallSkin[],
  exists(id: string) { return BallCatalog.all.some((s) => s.id === id); },
  get(id: string): BallSkin { return BallCatalog.all.find((s) => s.id === id) ?? BallCatalog.all[0]; },
};
