/** Whether a text is being typed, so that a phone shows its keyboard. */
const isTyping = (): boolean => document.activeElement instanceof HTMLInputElement && ['text', 'password'].includes(document.activeElement.type);

export interface Size { wide: number; high: number }

/** The size for the page. A keyboard that slides in covers a part of the page instead of squeezing it. */
export function sizeFor(visible: Size, before: Size | null, typing: boolean): Size {
  return typing && before && before.wide === visible.wide && visible.high < before.high ? before : visible;
}

let size: Size | null = null;

/**
 * Makes the page as large as what the browser shows. Phones can lay out a page larger than that, above all after they are turned
 * or while their bars slide away, and what is fixed to the bottom or the right then ends up outside the screen.
 * They don't always tell when it changes, so call this for every frame.
 */
export function fitScreen(): void {
  const view = window.visualViewport;
  const typing = isTyping();
  // Zooming in with two fingers shows a smaller part, but the page stays as large.
  const visible = view ? { wide: Math.round(view.width * view.scale), high: Math.round(view.height * view.scale) } : { wide: innerWidth, high: innerHeight };
  const next = sizeFor(visible, size, typing);
  if (next.wide !== size?.wide || next.high !== size.high) {
    size = next;
    document.body.style.width = `${next.wide}px`;
    document.body.style.height = `${next.high}px`;
  }
  if (!typing && (scrollX || scrollY)) scrollTo(0, 0);
}
