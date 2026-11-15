import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { ConfigProvider } from 'antd';
import ruRU from 'antd/locale/ru_RU';
import { MemoryRouter } from 'react-router-dom';
import { beforeEach, expect, it } from 'vitest';
import { AppRoutes } from '../../../app/router/AppRouter';
import { httpError, testUser } from '../../../test/authServer';
import { mockWorkTasksServer } from '../../../test/workTasksServer';

let mock: ReturnType<typeof mockWorkTasksServer>;
beforeEach(() => { mock = mockWorkTasksServer(); mock.server.user = { ...testUser, roles: ['Manager'] }; });

function open(path = '/tasks') {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false }, mutations: { retry: false } } });
  const view = render(<ConfigProvider locale={ruRU} theme={{ token: { motion: false } }}><QueryClientProvider client={client}>
    <MemoryRouter initialEntries={[path]}><AppRoutes /></MemoryRouter></QueryClientProvider></ConfigProvider>);
  return { client, ...view };
}
const lists = () => mock.transport.mock.calls.map(([c]) => c).filter(c => c.method === 'get' && c.url === '/work-tasks');

const styles = readFileSync([resolve(process.cwd(), 'src/styles.css'), resolve(process.cwd(), 'frontend/src/styles.css')]
  .find(candidate => { try { readFileSync(candidate); return true; } catch { return false; } })!, 'utf8');
function rules(): { selector: string; body: string }[] {
  return [...styles.matchAll(/([^{}]+)\{([^{}]*)\}/g)].map(match => ({ selector: match[1].trim(), body: match[2] }));
}

it('overdue filter control is a compact switch instead of a stretched bar', async () => {
  open(); await screen.findByRole('switch', { name: 'Только просроченные' });
  const control = screen.getByRole('switch', { name: 'Только просроченные' });
  const caption = control.closest('label');
  expect(caption?.textContent).toContain('Только просроченные');
  expect(caption?.classList.contains('task-filter-switch')).toBe(true);
});

it('overdue filter stays operable by mouse and keyboard and keeps server-side filtering', async () => {
  open(); const control = await screen.findByRole('switch', { name: 'Только просроченные' });
  await userEvent.click(control);
  await waitFor(() => expect(lists().at(-1)?.params).toMatchObject({ scope: 'created', page: 1, overdueOnly: true }));
  expect(control.getAttribute('aria-checked')).toBe('true');
  control.focus();
  await userEvent.keyboard(' ');
  await waitFor(() => expect(lists().at(-1)?.params).toMatchObject({ overdueOnly: false }));
  expect(control.getAttribute('aria-checked')).toBe('false');
});

it('filter reset still clears the overdue switch', async () => {
  open(); const control = await screen.findByRole('switch', { name: 'Только просроченные' });
  await userEvent.click(control);
  await waitFor(() => expect(lists().at(-1)?.params).toMatchObject({ overdueOnly: true }));
  await userEvent.click(screen.getByRole('button', { name: 'Сбросить фильтры' }));
  await waitFor(() => expect(lists().at(-1)?.params).toEqual({ scope: 'created', page: 1, pageSize: 20 }));
  expect((await screen.findByRole('switch', { name: 'Только просроченные' })).getAttribute('aria-checked')).toBe('false');
});

it('layout fix stays local to the tasks filter control', () => {
  const switchRules = rules().filter(rule => rule.selector.includes('.ant-switch'));
  expect(switchRules.length).toBeGreaterThan(0);
  for (const rule of switchRules) {
    expect(rule.selector).toContain('.task-filters');
    expect(rule.body).not.toMatch(/width\s*:/);
  }
  const scoped = rules().filter(rule => rule.selector.includes('.task-filter-switch'));
  expect(scoped.some(rule => rule.body.includes('align-items: flex-start'))).toBe(true);
});

it('no unrelated filter control regresses after the layout change', async () => {
  mock.tasks.readError = httpError(500);
  open(); await screen.findByText(/Не удалось загрузить данные/);
  expect(screen.getByRole('combobox', { name: 'Фильтр по приоритету' })).toBeTruthy();
  expect(screen.getByRole('textbox', { name: 'Дата с' })).toBeTruthy();
  expect(screen.getByRole('combobox', { name: 'Сортировка' })).toBeTruthy();
});
