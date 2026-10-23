import { expect, it } from 'vitest';
import { mockEquipmentServer, testEquipment } from '../../../test/equipmentServer';
import { httpError } from '../../../test/authServer';
import { changeEquipment, getEquipment, listEquipment } from './equipment';
import { EquipmentApiError, equipmentErrorMessage } from './errors';
import { emptyEquipment } from '../types';
import { validIp } from '../components/validation';

it('passes cancellation and obtains fresh CSRF for POST, PUT and DELETE', async () => {
  const mock = mockEquipmentServer(); const signal = new AbortController().signal;
  await listEquipment({ page: 1, pageSize: 20 }, signal); await getEquipment(testEquipment.id, signal);
  await changeEquipment({ kind: 'create', request: { ...emptyEquipment, name: 'Device' } }, signal);
  await changeEquipment({ kind: 'update', id: testEquipment.id, request: emptyEquipment }, signal);
  await changeEquipment({ kind: 'delete', id: testEquipment.id }, signal);
  expect(mock.server.csrfCalls).toBe(3);
  const calls = mock.transport.mock.calls.map(([config]) => config);
  expect(calls.every(config => config.signal === signal)).toBe(true);
  expect(calls.filter(config => config.method !== 'get').map(config => config.headers?.['X-CSRF-TOKEN']))
    .toEqual(['user-csrf', 'user-csrf', 'user-csrf']);
});
it.each([400, 401, 403, 404, 409, 500])('safely maps HTTP %i and camelCase field errors', async status => {
  const mock = mockEquipmentServer(); const error = httpError(status, 'private SQL details');
  error.response!.data.errors = { IpAddress: ['Проверьте IP'], ClassroomId: ['Кабинет отсутствует'], Unknown: ['private'] };
  mock.equipment.error = error;
  let caught: unknown; try { await listEquipment({ page: 1, pageSize: 20 }, new AbortController().signal); } catch (e) { caught = e; }
  expect(caught).toBeInstanceOf(EquipmentApiError);
  expect((caught as EquipmentApiError).fields).toEqual({ ipAddress: ['Проверьте IP'], classroomId: ['Кабинет отсутствует'] });
  expect(equipmentErrorMessage(caught)).not.toContain('private'); expect(caught).not.toHaveProperty('response'); expect(caught).not.toHaveProperty('config');
});
it.each(['192.168.10.103', '::1', '2001:db8::1', '', null])('accepts optional IPv4/IPv6 %s', value => expect(validIp(value)).toBe(true));
it.each(['invalid', '010.0.0.1', '999.1.1.1', '127.1', '[::1]', 'fe80::1%1', '1.2.3.4:80'])('rejects invalid IP %s', value => expect(validIp(value)).toBe(false));

it('forwards every search/filter/sort parameter and the signal without obtaining CSRF for GET', async () => {
  const mock = mockEquipmentServer(); const signal = new AbortController().signal;
  const params = { page: 2, pageSize: 10, search: 'Киосера%_\\', type: 'Printer' as const, status: 'Active' as const,
    classroomId: testEquipment.classroomId!, withoutClassroom: false, sortBy: 'classroomNumber' as const, sortDirection: 'desc' as const };
  await listEquipment(params, signal);
  expect(mock.transport.mock.lastCall![0]).toMatchObject({ params, signal }); expect(mock.server.csrfCalls).toBe(0);
});
