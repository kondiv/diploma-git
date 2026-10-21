import { useLayoutEffect, useRef, type TextareaHTMLAttributes } from 'react';

export function AutoSizeTextarea(props: TextareaHTMLAttributes<HTMLTextAreaElement>) {
  const reference = useRef<HTMLTextAreaElement>(null);
  useLayoutEffect(() => {
    const node = reference.current;
    if (!node) return;
    const resize = () => { node.style.height = '0px'; node.style.height = `${node.scrollHeight}px`; };
    resize();
    let width = node.clientWidth;
    const observer = new ResizeObserver(() => {
      if (node.clientWidth > 0 && node.clientWidth !== width) { width = node.clientWidth; resize(); }
    });
    observer.observe(node);
    let disposed = false;
    void document.fonts.ready.then(() => { if (!disposed) resize(); });
    return () => { disposed = true; observer.disconnect(); };
  }, [props.value, props.style]);
  return <textarea {...props} rows={1} ref={reference} />;
}
