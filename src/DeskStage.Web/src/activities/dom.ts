export function add<K extends keyof HTMLElementTagNameMap>(parent: HTMLElement, tag: K, className = '', text = '') {
  const element = document.createElement(tag);
  element.className = className;
  element.textContent = text;
  parent.append(element);
  return element;
}

export function addButton(parent: HTMLElement, text: string, onClick: () => void) {
  const button = add(parent, 'button', '', text);
  button.type = 'button';
  // Never focused, so that no key typed afterwards can press it again.
  button.addEventListener('mousedown', (event) => event.preventDefault());
  button.addEventListener('click', onClick);
  return button;
}

export const TREATS = [['chicken', 'Gà'], ['salmon', 'Cá hồi'], ['lobster', 'Tôm hùm']] as const;
