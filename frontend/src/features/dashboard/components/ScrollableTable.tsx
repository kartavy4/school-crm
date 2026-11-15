import { useRef, type KeyboardEvent, type ReactNode } from 'react';

// A wide table of the panel scrolls inside its card. Ant Design does not make the scroll area
// focusable, so the region around the table is focusable and forwards the horizontal keys
// to the table itself: the data stays reachable without a mouse.
export function ScrollableTable({ label, children }: { label: string; children: ReactNode }) {
  const containerRef = useRef<HTMLDivElement>(null);

  const onKeyDown = (event: KeyboardEvent<HTMLDivElement>) => {
    // Only the focused region itself scrolls the table. A focused link, cell or control keeps
    // its own keys, and a modified key keeps the usual navigation of the browser.
    if (event.target !== event.currentTarget) return;
    if (event.ctrlKey || event.metaKey || event.altKey || event.shiftKey) return;
    const scrollArea = containerRef.current?.querySelector<HTMLElement>('.ant-table-content');
    if (!scrollArea) return;
    const maxScroll = scrollArea.scrollWidth - scrollArea.clientWidth;
    if (maxScroll <= 0) return;
    const step = Math.max(80, Math.round(scrollArea.clientWidth * 0.8));
    const targets: Record<string, number> = {
      ArrowRight: scrollArea.scrollLeft + step,
      ArrowLeft: scrollArea.scrollLeft - step,
      Home: 0,
      End: maxScroll,
    };
    const target = targets[event.key];
    if (target === undefined) return;
    event.preventDefault();
    scrollArea.scrollTo({ left: Math.min(Math.max(target, 0), maxScroll) });
  };

  return <div ref={containerRef} className="dashboard-table-scroll" role="region" aria-label={label}
    tabIndex={0} onKeyDown={onKeyDown}>{children}</div>;
}
