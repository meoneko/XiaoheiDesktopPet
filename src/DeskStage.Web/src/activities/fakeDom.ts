// Just enough of the DOM for the activities to be run by a test.
export class FakeElement {
  className = '';
  textContent = '';
  type = '';
  hidden = false;
  disabled = false;
  ariaPressed: string | null = null;
  style: Record<string, string> = {};
  children: FakeElement[] = [];
  parent: FakeElement | undefined;
  classList = {
    contains: (name: string) => this.className.split(' ').includes(name),
    add: (name: string) => this.classList.toggle(name, true),
    remove: (name: string) => this.classList.toggle(name, false),
    toggle: (name: string, isOn = !this.classList.contains(name)) => {
      const others = this.className.split(' ').filter((other) => other && other !== name);
      this.className = (isOn ? [...others, name] : others).join(' ');
    },
  };
  private listeners: Record<string, () => void> = {};

  append(child: FakeElement) {
    child.parent = this;
    this.children.push(child);
  }

  remove() {
    this.parent?.children.splice(this.parent.children.indexOf(this), 1);
    this.parent = undefined;
  }

  addEventListener(type: string, listener: () => void) {
    this.listeners[type] = listener;
  }

  click() {
    if (!this.disabled) {
      this.listeners.click?.();
    }
  }

  find(text: string): FakeElement | undefined {
    if (this.textContent === text) {
      return this;
    }
    return this.children.map((child) => child.find(text)).find(Boolean);
  }
}

export const fakeDocument = { createElement: () => new FakeElement() };
