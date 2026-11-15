import { render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { ConfigProvider } from 'antd';
import ruRU from 'antd/locale/ru_RU';
import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { MemoryRouter } from 'react-router-dom';
import { beforeEach, expect, it, vi } from 'vitest';
import { AppRoutes } from '../../../app/router/AppRouter';
import { testUser } from '../../../test/authServer';
import { mockDashboardServer } from '../../../test/dashboardServer';

let mock: ReturnType<typeof mockDashboardServer>;
beforeEach(() => { mock = mockDashboardServer(); });

function openApp(path = '/') {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false }, mutations: { retry: false } } });
  const view = render(<ConfigProvider locale={ruRU} theme={{ token: { motion: false } }}><QueryClientProvider client={client}>
    <MemoryRouter initialEntries={[path]}><AppRoutes /></MemoryRouter>
  </QueryClientProvider></ConfigProvider>);
  return { client, ...view };
}

const styles = readFileSync(resolve(process.cwd(), 'src/styles.css'), 'utf8');

// The dashboard keeps its wide tables inside the cards. The rules below are the guard of that layout:
// without them a vertical Ant Space inside a card is measured by its content and leaves the page.
it('keeps the containment styles of the dashboard', () => {
  expect(styles).toMatch(/\.dashboard-card \.ant-space-vertical\s*\{[^}]*width:\s*100%/);
  expect(styles).toMatch(/\.dashboard-card \.ant-card-body,\s*\.dashboard-card \.ant-space-item\s*\{[^}]*min-width:\s*0/);
  expect(styles).toMatch(/\.dashboard-card \.ant-table-wrapper \.ant-table-cell\s*\{[^}]*overflow-wrap:\s*anywhere/);
  expect(styles).toMatch(/\.dashboard-stats\s*\{[^}]*display:\s*grid/);
  expect(styles).toMatch(/\.dashboard-table-scroll\s*\{[^}]*overflow-x:\s*auto/);
});

it('does not hide the horizontal overflow of the page instead of fixing it', () => {
  expect(styles).not.toMatch(/(^|[^-\w])body[^{]*\{[^}]*overflow-x:\s*hidden/);
  expect(styles).not.toMatch(/(^|[^-\w])html[^{]*\{[^}]*overflow-x:\s*hidden/);
});

it('places every dashboard table inside a focusable scroll region', async () => {
  mock.server.user = { ...testUser, roles: ['Admin'] }; openApp();
  await screen.findByText('Критические и срочные');
  const cards = document.querySelectorAll('.dashboard-card');
  expect(cards.length).toBeGreaterThan(0);
  for (const card of cards) {
    if (!card.querySelector('table')) continue;
    const region = card.querySelector('.dashboard-table-scroll');
    expect(region).not.toBeNull();
    expect(region?.getAttribute('role')).toBe('region');
    expect(region?.getAttribute('tabindex')).toBe('0');
    expect(region?.getAttribute('aria-label')).toBeTruthy();
  }
});

it('keeps the urgent table of the administrator inside its own card', async () => {
  mock.server.user = { ...testUser, roles: ['Admin'] }; openApp();
  const title = await screen.findByText('Критические и срочные');
  const card = title.closest('.dashboard-card') as HTMLElement;
  const region = within(card).getByRole('region', { name: 'Критические и срочные' });
  expect(region.querySelector('table')).not.toBeNull();
  // The vertical stack of the card must not measure the table: it stays a block of the card body.
  const stack = card.querySelector('.ant-space-vertical');
  expect(stack).not.toBeNull();
  expect(stack?.closest('.ant-card-body')).not.toBeNull();
});

it('places the counters of the panel in one grid', async () => {
  mock.server.user = { ...testUser, roles: ['Admin'] }; openApp();
  await screen.findByText('Новые заявки');
  const grid = document.querySelector('.dashboard-stats');
  expect(grid).not.toBeNull();
  expect(grid?.querySelectorAll('.ant-card').length).toBe(7);
});

it('scrolls the table of the region with the horizontal keys', async () => {
  mock.server.user = { ...testUser, roles: ['Admin'] }; openApp();
  const region = await screen.findByRole('region', { name: 'Критические и срочные' });
  const content = region.querySelector('.ant-table-content') as HTMLElement;
  Object.defineProperty(content, 'clientWidth', { value: 300, configurable: true });
  Object.defineProperty(content, 'scrollWidth', { value: 900, configurable: true });
  const scrollTo = vi.fn();
  (content as unknown as { scrollTo: unknown }).scrollTo = scrollTo;

  region.focus();
  await userEvent.keyboard('{ArrowRight}');
  expect(scrollTo).toHaveBeenCalledWith({ left: 240 });

  scrollTo.mockClear();
  await userEvent.keyboard('{End}');
  expect(scrollTo).toHaveBeenCalledWith({ left: 600 });
});

it('scrolls the table with ArrowLeft and Home while the region itself is focused', async () => {
  mock.server.user = { ...testUser, roles: ['Admin'] }; openApp();
  const region = await screen.findByRole('region', { name: 'Критические и срочные' });
  const content = region.querySelector('.ant-table-content') as HTMLElement;
  Object.defineProperty(content, 'clientWidth', { value: 300, configurable: true });
  Object.defineProperty(content, 'scrollWidth', { value: 900, configurable: true });
  Object.defineProperty(content, 'scrollLeft', { value: 500, writable: true, configurable: true });
  const scrollTo = vi.fn();
  (content as unknown as { scrollTo: unknown }).scrollTo = scrollTo;

  region.focus();
  const left = new KeyboardEvent('keydown', { key: 'ArrowLeft', bubbles: true, cancelable: true });
  region.dispatchEvent(left);
  expect(left.defaultPrevented).toBe(true);
  expect(scrollTo).toHaveBeenCalledWith({ left: 260 });

  scrollTo.mockClear();
  const home = new KeyboardEvent('keydown', { key: 'Home', bubbles: true, cancelable: true });
  region.dispatchEvent(home);
  expect(home.defaultPrevented).toBe(true);
  expect(scrollTo).toHaveBeenCalledWith({ left: 0 });

  // The right edge of the range is kept even from the last position.
  scrollTo.mockClear();
  const right = new KeyboardEvent('keydown', { key: 'ArrowRight', bubbles: true, cancelable: true });
  region.dispatchEvent(right);
  expect(scrollTo).toHaveBeenCalledWith({ left: 600 });
});

it('keeps the native keys of a focused link inside the region', async () => {
  mock.server.user = { ...testUser, roles: ['Admin'] }; openApp();
  const region = await screen.findByRole('region', { name: 'Критические и срочные' });
  const content = region.querySelector('.ant-table-content') as HTMLElement;
  Object.defineProperty(content, 'clientWidth', { value: 300, configurable: true });
  Object.defineProperty(content, 'scrollWidth', { value: 900, configurable: true });
  const scrollTo = vi.fn();
  (content as unknown as { scrollTo: unknown }).scrollTo = scrollTo;

  const link = within(region).getByRole('link', { name: 'Проверить сеть' });
  link.focus();
  const end = new KeyboardEvent('keydown', { key: 'End', bubbles: true, cancelable: true });
  link.dispatchEvent(end);
  expect(end.defaultPrevented).toBe(false);
  expect(scrollTo).not.toHaveBeenCalled();
});

it('keeps the modified keys of the browser', async () => {
  mock.server.user = { ...testUser, roles: ['Admin'] }; openApp();
  const region = await screen.findByRole('region', { name: 'Критические и срочные' });
  const content = region.querySelector('.ant-table-content') as HTMLElement;
  Object.defineProperty(content, 'clientWidth', { value: 300, configurable: true });
  Object.defineProperty(content, 'scrollWidth', { value: 900, configurable: true });
  const scrollTo = vi.fn();
  (content as unknown as { scrollTo: unknown }).scrollTo = scrollTo;

  region.focus();
  for (const modifier of [{ ctrlKey: true }, { metaKey: true }, { altKey: true }, { shiftKey: true }]) {
    const event = new KeyboardEvent('keydown', { key: 'ArrowRight', bubbles: true, cancelable: true, ...modifier });
    region.dispatchEvent(event);
    expect(event.defaultPrevented).toBe(false);
  }
  expect(scrollTo).not.toHaveBeenCalled();
});

it('keeps the manager panel in the same layout', async () => {
  mock.server.user = { ...testUser, roles: ['Manager'] }; openApp();
  await screen.findByText('Срочные поручения');
  expect(screen.getByRole('region', { name: 'Срочные поручения' })).toBeTruthy();
  expect(document.querySelector('.dashboard-stats')).not.toBeNull();
});

it('keeps the teacher panel in the same layout', async () => {
  mock.server.user = { ...testUser, roles: ['Teacher'] }; openApp();
  await screen.findByText('Мои открытые заявки');
  expect(screen.getByRole('region', { name: 'Мои открытые заявки' })).toBeTruthy();
  expect(screen.getByRole('region', { name: 'Последние изменения статусов' })).toBeTruthy();
});
