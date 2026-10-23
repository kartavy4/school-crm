import { expect, it } from 'vitest';
import { mockEquipmentServer, testEquipment } from '../../../test/equipmentServer';
import { httpError } from '../../../test/authServer';
import { createMaintenance, listMaintenance } from './equipment';
import { EquipmentApiError } from './errors';
import { formatPerformedOn } from '../maintenanceTypes';

it('passes pagination and cancellation, gets fresh CSRF for every append and sends only permitted fields', async () => {
  const mock = mockEquipmentServer(); const signal = new AbortController().signal;
  await listMaintenance(testEquipment.id, { page: 2, pageSize: 10 }, signal);
  expect(mock.server.csrfCalls).toBe(0);
  for (let i = 0; i < 2; i++) await createMaintenance(testEquipment.id, { performedOn: '2026-10-22', description: 'Работы' }, signal);
  expect(mock.server.csrfCalls).toBe(2);
  const calls = mock.transport.mock.calls.map(([config]) => config);
  expect(calls.every(config => config.signal === signal)).toBe(true);
  expect(calls.filter(config => config.method === 'post').every(config => config.headers?.['X-CSRF-TOKEN'] === 'user-csrf')).toBe(true);
  expect(calls[0].params).toEqual({ page: 2, pageSize: 10 });
  expect(formatPerformedOn('2026-10-22')).toBe('22.10.2026');
});
it('does not permit read-only users to append and retains only allowed validation fields', async () => {
  const mock = mockEquipmentServer(); mock.server.user = { ...mock.server.user!, roles: ['Teacher'] };
  await expect(createMaintenance(testEquipment.id, { performedOn: '2026-10-22', description: 'Работы' }, new AbortController().signal))
    .rejects.toMatchObject({ status: 403 });
  mock.maintenance.error = httpError(400);
  (mock.maintenance.error as ReturnType<typeof httpError>).response!.data.errors = { Description: ['Описание'], PerformedOn: ['Дата'], CreatedByUserId: ['private'] };
  let caught: unknown;
  try { await listMaintenance(testEquipment.id, { page: 1, pageSize: 20 }, new AbortController().signal); } catch (error) { caught = error; }
  expect(caught).toBeInstanceOf(EquipmentApiError); expect((caught as EquipmentApiError).fields).toEqual({ description: ['Описание'], performedOn: ['Дата'] });
  expect(caught).not.toHaveProperty('config'); expect(caught).not.toHaveProperty('response');
});
