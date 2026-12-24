type Child = Node | string | number | null | undefined | false;
type Attrs = Record<string, unknown> & { class?: string; style?: string; onclick?: (e: MouseEvent) => void };

/** Builds a DOM element: h('button', {class: 'alt', onclick}, 'Play'). */
export function h<K extends keyof HTMLElementTagNameMap>(tag: K, attrs: Attrs | null = null, ...kids: (Child | Child[])[]): HTMLElementTagNameMap[K] {
  const e = document.createElement(tag);
  if (attrs)
    for (const [k, v] of Object.entries(attrs)) {
      if (v === undefined || v === null || v === false) continue;
      if (k.startsWith('on') && typeof v === 'function') e.addEventListener(k.slice(2), v as EventListener);
      else if (k === 'class') e.className = String(v);
      else if (k === 'style') e.setAttribute('style', String(v));
      else if (k in e && typeof v !== 'string') (e as unknown as Record<string, unknown>)[k] = v;
      else e.setAttribute(k, v === true ? '' : String(v));
    }
  for (const k of kids.flat()) if (k !== null && k !== undefined && k !== false) e.append(k instanceof Node ? k : String(k));
  return e;
}

const root = document.getElementById('ui')!;
let current: HTMLElement | null = null;

/** Replaces whatever screen or HUD is showing. Pass null to clear. */
export function show(node: HTMLElement | null) {
  current?.remove();
  current = node;
  if (node) root.append(node);
}

export const banner = (() => {
  const el = h('div', { id: 'banner' });
  document.body.append(el);
  let timer = 0;
  return (text: string, sub = '', ms = 1300) => {
    el.replaceChildren(text, ...(sub ? [h('small', null, sub)] : []));
    el.classList.add('on');
    clearTimeout(timer);
    timer = window.setTimeout(() => el.classList.remove('on'), ms);
  };
})();

export const toast = (() => {
  const el = h('div', { id: 'toast' });
  document.body.append(el);
  let timer = 0;
  return (text: string, ms = 1800) => {
    el.textContent = text;
    el.classList.add('on');
    clearTimeout(timer);
    timer = window.setTimeout(() => el.classList.remove('on'), ms);
  };
})();

export const hint = (() => {
  const el = h('div', { id: 'hint' });
  document.body.append(el);
  return (text: string) => { el.textContent = text; };
})();

export const fmt = (n: number) => Math.round(n).toLocaleString('en-US');

export function shirt(kit: string, trim: string, label = '', stripes = '') {
  const bg = stripes ? `repeating-linear-gradient(90deg,${kit} 0 4px,${stripes} 4px 8px)` : kit;
  const s = h('span', { class: 'shirt', style: `background:${bg};border-top-color:${trim};color:${trim};text-shadow:${stripes ? `0 0 3px ${kit}` : 'none'}` }, label);
  return s;
}

export function confirmBox(text: string, yes: string, onYes: () => void, onNo: () => void) {
  show(h('div', { class: 'screen' },
    h('h2', null, text),
    h('div', { class: 'row' }, h('button', { onclick: onYes }, yes), h('button', { class: 'alt', onclick: onNo }, 'Cancel'))));
}
