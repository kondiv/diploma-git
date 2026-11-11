import type { EditorProjection } from '../../api/documentEditor';

/** Применяет только готовую серверную разметку, сохраняя неизменившиеся DOM-узлы. */
export class ServerProjectionRenderer {
  private root: Element | null = null;
  private markup = new Map<string, string>();
  private urls = new Map<string, string>();

  render(host: HTMLElement, projection: EditorProjection) {
    for (const [id, asset] of Object.entries(projection.assets ?? {})) {
      if (this.urls.has(id)) continue;
      const binary = atob(asset.dataBase64);
      const bytes = new Uint8Array(binary.length);
      for (let index = 0; index < binary.length; index++) bytes[index] = binary.charCodeAt(index);
      this.urls.set(id, URL.createObjectURL(new Blob([bytes], { type: asset.contentType })));
    }
    if (projection.fragmentOrder) {
      this.renderFragments(host, projection);
      return;
    }
    const template = document.createElement('template');
    template.innerHTML = projection.html;
    const incoming = template.content.firstElementChild;
    if (!incoming) return;
    const previous = this.root;
    if (!previous || previous.parentElement !== host) {
      this.markup.clear();
      for (const child of Array.from(incoming.children)) this.markup.set(this.key(child), child.outerHTML);
      this.hydrate(incoming);
      host.replaceChildren(incoming);
      this.root = incoming;
      return;
    }
    for (const attribute of Array.from(previous.attributes)) {
      if (!incoming.hasAttribute(attribute.name)) previous.removeAttribute(attribute.name);
    }
    for (const attribute of Array.from(incoming.attributes)) previous.setAttribute(attribute.name, attribute.value);
    const existing = new Map(Array.from(previous.children).map(child => [this.key(child), child]));
    const retained = new Set<Element>();
    const nextMarkup = new Map<string, string>();
    let cursor = previous.firstElementChild;
    for (const child of Array.from(incoming.children)) {
      const key = this.key(child);
      const html = child.outerHTML;
      const old = existing.get(key);
      let rendered = child;
      if (old && this.markup.get(key) === html) rendered = old;
      else this.hydrate(rendered);
      if (rendered === cursor) {
        cursor = cursor.nextElementSibling;
      } else if (old && old === cursor) {
        previous.replaceChild(rendered, old);
        cursor = rendered.nextElementSibling;
      } else {
        previous.insertBefore(rendered, cursor);
      }
      retained.add(rendered);
      nextMarkup.set(key, html);
    }
    for (const child of Array.from(previous.children)) {
      if (!retained.has(child)) child.remove();
    }
    this.markup = nextMarkup;
  }

  private renderFragments(host: HTMLElement, projection: EditorProjection) {
    if (!this.root || this.root.parentElement !== host) {
      this.root = document.createElement('div');
      this.root.className = 'server-document';
      this.markup.clear();
      host.replaceChildren(this.root);
    }
    this.root.setAttribute('style', projection.canvasStyle ?? '');
    const existing = new Map(Array.from(this.root.children).map(child => [child.getAttribute('data-view-key'), child]));
    const retained = new Set<Element>();
    const nextMarkup = new Map<string, string>();
    let cursor = this.root.firstElementChild;
    for (const key of projection.fragmentOrder!) {
      const html = projection.fragments?.[key];
      const old = existing.get(key);
      let rendered = old;
      if (!old || this.markup.get(key) !== html) {
        if (html == null) throw new Error('Неполное серверное представление документа.');
        const template = document.createElement('template');
        template.innerHTML = html;
        rendered = template.content.firstElementChild ?? undefined;
        if (!rendered) continue;
        rendered.setAttribute('data-view-key', key);
        this.hydrate(rendered);
      }
      if (rendered === cursor) {
        cursor = cursor!.nextElementSibling;
      } else if (old && old === cursor) {
        this.root.replaceChild(rendered!, old);
        cursor = rendered!.nextElementSibling;
      } else {
        this.root.insertBefore(rendered!, cursor);
      }
      retained.add(rendered!);
      nextMarkup.set(key, html!);
    }
    for (const child of Array.from(this.root.children)) {
      if (!retained.has(child)) child.remove();
    }
    this.markup = nextMarkup;
  }

  private key(element: Element): string {
    return element.id || element.getAttribute('aria-label') || element.outerHTML;
  }

  private hydrate(element: Element) {
    for (const image of element.querySelectorAll<HTMLImageElement>('img[data-editor-asset]')) {
      const id = image.dataset.editorAsset!;
      const url = this.urls.get(id);
      if (url) image.src = url;
    }
  }

  dispose() {
    for (const url of this.urls.values()) URL.revokeObjectURL(url);
    this.urls.clear();
    this.markup.clear();
    this.root = null;
  }
}
