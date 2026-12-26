import { ads } from './adkit';
import { save, persist } from './store';
import { h, show, fmt, toast } from './ui';
import { sfx } from './audio';

/** Leaves a results screen: sometimes with an ad between the two games, always on to what comes next, and only once. */
export function leave(next: () => void) {
  let going = false;
  return () => {
    if (going) return;
    going = true;
    void ads.pause().then(next);
  };
}

const watch = 'Watch an ad: ';
const missed = () => toast('No reward this time: the ad has to play to the end.', 2600);

/** A button that doubles the coins just won. shown: the element that says how many. Null when there is no ad to watch. */
export function doubleCoins(coins: number, shown: HTMLElement) {
  if (coins <= 0 || !ads.canReward) return null;
  const b = h('button', {
    class: 'reward', onclick: async () => {
      b.disabled = true;
      const paid = await ads.reward();
      b.remove();
      if (!paid) return missed();
      save.coins += coins;
      persist();
      sfx.coin();
      shown.textContent = `+${fmt(coins * 2)}`;
    },
  }, watch, h('b', null, 'double coins'));
  return b;
}

/** After the last miss: one more life for an ad. Calls back with whether the run goes on. */
export function offerLife(score: number, answer: (goOn: boolean) => void) {
  const choose = h('div', { class: 'row' },
    h('button', {
      class: 'reward', onclick: async () => {
        choose.remove();
        const paid = await ads.reward();
        if (!paid) missed();
        answer(paid);
      },
    }, watch, h('b', null, '+1 life')),
    h('button', { class: 'alt', onclick: () => { choose.remove(); answer(false); } }, 'End run'));
  show(h('div', { class: 'screen' },
    h('h2', null, 'One more life?'),
    h('p', { class: 'sub' }, `You have ${fmt(score)} points. Keep your score and go on. You can do this once in a run.`),
    choose));
}

/** The choice between personal and general ads: before the first ad, and from the About screen at any time. */
export function adChoice(back: () => void) {
  const pick = (personal: boolean) => () => { sfx.click(); void ads.choose(personal); back(); };
  const ask = async () => {
    const first = ads.mustAsk;
    sfx.click();
    if (!(await ads.ask()) && !first) toast('Allow tracking for Swerve FC in the iPhone\'s Settings first.', 3200);
    back();
  };
  const now = ads.mustAsk ? null : h('p', { class: 'dim' }, `Now: ${ads.personal ? 'personal ads' : 'general ads only'}.`);
  const buttons = !ads.phoneAsks
    ? [h('button', { class: 'alt', onclick: pick(true) }, 'Personal ads'), h('button', { class: 'alt', onclick: pick(false) }, 'General ads only')]
    : ads.mustAsk ? [h('button', { onclick: ask }, 'Continue')]
      : [ads.personal ? h('button', { class: 'alt', onclick: pick(false) }, 'General ads only') : h('button', { class: 'alt', onclick: ask }, 'Personal ads'),
        h('button', { class: 'ghost', onclick: back }, 'Back')];
  show(h('div', { class: 'screen' },
    h('h2', null, 'Ads keep Swerve FC free'),
    h('p', { class: 'sub' }, 'You see them between games, never while you play. Some you can choose to watch for a reward.'),
    h('p', { class: 'sub' }, 'With personal ads, Unity and its partners use data about you and this phone, such as its advertising ID and how you use apps, to pick ads that fit you. '
      + 'General ads don\'t use it for that. The game is the same either way.'),
    ads.mustAsk && ads.phoneAsks && h('p', { class: 'sub' }, 'Your iPhone asks you next. You can change your answer later, in About.'),
    now,
    h('div', { class: 'row' }, buttons),
    h('a', { class: 'dim', href: 'https://unity.com/legal/game-player-and-app-user-privacy-policy', target: '_blank', rel: 'noopener' }, 'What Unity does with your data')));
}
