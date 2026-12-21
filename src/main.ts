import './style.css';
import { save } from './game/store';
import { sfx } from './game/audio';
import { mainMenu } from './game/menu';
import './game/screens';
import './game/app';

sfx.setMuted(save.muted);

// Startup splash: "Powered by Pizza Technologies", then the menu.
const splash = document.getElementById('splash');
mainMenu();
if (splash) {
  setTimeout(() => {
    splash.classList.add('out');
    setTimeout(() => splash.remove(), 600);
  }, 1800);
}
