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
