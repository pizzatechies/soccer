import type { AdEvent, AdKit } from './ads';
import { h } from './ui';

/** Development only: a stand-in for LevelPlay in a browser. ?ads=pretend, ?ads=iphone (the phone asks), ?ads=none (never loads). */
export function pretendKit(how: string): AdKit {
  let tell: (e: AdEvent) => void = () => {};
  return {
    listen: (f) => { tell = f; },
    start: async () => {},
    choose: async () => {},
    load: async ({ kind }) => { setTimeout(() => tell({ kind, what: how === 'none' ? 'loadFailed' : 'loaded' }), 300); },
    show: async ({ kind }) => {
      const end = (paid: boolean) => { ad.remove(); if (paid) tell({ kind, what: 'rewarded' }); tell({ kind, what: 'closed' }); };
      const ad = h('div', { id: 'pretend-ad', style: 'position:fixed;inset:0;z-index:99;background:#222;color:#fff;display:grid;place-content:center;gap:16px;text-align:center' },
        `Pretend ad (${kind})`, h('button', { onclick: () => end(kind === 'rewarded') }, 'Watched'), h('button', { onclick: () => end(false) }, 'Closed early'));
      document.body.append(ad);
      tell({ kind, what: 'shown' });
    },
    ...(how === 'iphone' && { track: async () => window.confirm('Allow "Swerve FC" to track?') }),
  };
}
