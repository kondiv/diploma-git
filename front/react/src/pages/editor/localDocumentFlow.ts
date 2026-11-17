interface Box { top: number; height: number }

export function previewOffsets(boxes: Box[], heights: Map<number, number>): number[] {
  let shift = 0;
  return boxes.map((box, index) => {
    const top = box.top + shift;
    shift += (heights.get(index) ?? box.height) - box.height;
    return top;
  });
}

/** Временная экранная геометрия. Серверные страницы и содержимое не меняются. */
export class LocalDocumentFlow {
  private root: HTMLElement | null = null;
  private originalHeight = '';
  private boxes: { element: HTMLElement; top: number; height: number; topStyle: string; heightStyle: string }[] = [];
  private dirty = new Set<HTMLElement>();

  prepare(root: HTMLElement) {
    if (this.root === root) return;
    this.root = root;
    this.originalHeight = root.style.height;
    this.boxes = Array.from(root.children)
      .filter((element): element is HTMLElement => element instanceof HTMLElement && element.id.startsWith('block-'))
      .map(element => ({ element, top: element.offsetTop, height: element.getBoundingClientRect().height,
        topStyle: element.style.top, heightStyle: element.style.height }));
  }

  update(element: HTMLElement) {
    this.dirty.add(element);
    element.style.height = 'auto';
    element.style.overflowWrap = 'anywhere';
    const heights = new Map<number, number>();
    this.boxes.forEach((box, index) => {
      if (this.dirty.has(box.element)) heights.set(index, box.element.getBoundingClientRect().height);
    });
    const positions = previewOffsets(this.boxes, heights);
    let growth = 0;
    this.boxes.forEach((box, index) => {
      box.element.style.top = `${positions[index]}px`;
      growth += (heights.get(index) ?? box.height) - box.height;
    });
    if (this.root) this.root.style.height = `${Math.max(0, parseFloat(this.originalHeight) + growth)}px`;
  }

  restore() {
    for (const box of this.boxes) {
      box.element.style.top = box.topStyle;
      box.element.style.height = box.heightStyle;
    }
    if (this.root) this.root.style.height = this.originalHeight;
    this.root = null;
    this.boxes = [];
    this.dirty.clear();
  }
}
