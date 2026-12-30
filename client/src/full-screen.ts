import { icon } from './icons.ts';

/** iPads and older Safaris have the same functions under names of their own. */
interface OldDocument { webkitFullscreenElement?: Element | null; webkitExitFullscreen?: () => void; webkitFullscreenEnabled?: boolean }
interface OldElement { webkitRequestFullscreen?: () => void }

/** What to do in a browser that doesn't let pages fill the screen. */
export function adviceFor(userAgent: string): { title: string; steps: string[] } {
  return /iPhone|iPod/.test(userAgent)
    ? { title: 'Full screen on an iPhone', steps: ['iPhones only let games fill the screen when you open them from the home screen.', '1. Open this page in Safari.', '2. Tap Share, then Add to Home Screen.', '3. Start Asteroids from its new icon.'] }
    : { title: 'No full screen here', steps: ["This browser doesn't let pages fill the screen. If you opened the game from a message, open it in your usual browser instead."] };
}

/** The button that fills the screen with the game, and the way back. */
export function addFullScreenButton(): void {
  const button = document.querySelector<HTMLButtonElement>('#full-screen')!;
  const help = document.querySelector<HTMLDialogElement>('#full-screen-help')!;
  const page = document.documentElement as HTMLElement & OldElement;
  const old = document as Document & OldDocument;
  const isFull = () => Boolean(document.fullscreenElement ?? old.webkitFullscreenElement);

  const explain = () => {
    const { title, steps } = adviceFor(navigator.userAgent);
    help.querySelector('h2')!.textContent = title;
    help.querySelector('div')!.replaceChildren(...steps.map((step) => {
      const line = document.createElement('p');
      line.textContent = step;
      return line;
    }));
    help.showModal();
  };
  const enter = async () => {
    if (!(document.fullscreenEnabled || old.webkitFullscreenEnabled)) return explain();
    try {
      if (page.requestFullscreen) await page.requestFullscreen({ navigationUI: 'hide' });
      else if (page.webkitRequestFullscreen) page.webkitRequestFullscreen();
      else return explain();
    } catch {
      return explain();
    }
    // Android can keep the game sideways while it fills the screen. Others refuse, which is fine.
    if (matchMedia('(pointer: coarse)').matches) await (screen.orientation as ScreenOrientation & { lock?: (to: string) => Promise<void> })?.lock?.('landscape').catch(() => {});
  };
  const show = () => {
    const label = isFull() ? 'Leave full screen' : 'Full screen';
    button.title = label;
    button.setAttribute('aria-label', label);
    button.replaceChildren(icon(isFull() ? 'shrink' : 'grow'));
  };

  // Started from the home screen it already fills the screen.
  button.hidden = matchMedia('(display-mode: standalone)').matches || (matchMedia('(display-mode: fullscreen)').matches && !isFull() && matchMedia('(pointer: coarse)').matches);
  button.onclick = () => {
    button.blur(); // Or space would press it again instead of firing.
    if (!isFull()) void enter();
    else if (document.exitFullscreen) void document.exitFullscreen();
    else old.webkitExitFullscreen?.();
  };
  help.querySelector('button')!.onclick = () => help.close();
  for (const event of ['fullscreenchange', 'webkitfullscreenchange']) document.addEventListener(event, show);
  show();
}
