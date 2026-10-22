import { expect, it } from 'vitest';
import { mockClassroomsServer, testClassroom } from '../../../test/classroomsServer';
import { httpError } from '../../../test/authServer';
import { getClassroom, listClassrooms, saveClassroom } from './classrooms';
import { ClassroomsApiError, classroomsErrorMessage } from './errors';

it('passes cancellation to list/detail and fetches fresh CSRF for every mutation', async () => {
  const mock = mockClassroomsServer();
  const signal = new AbortController().signal;
  await listClassrooms({ page: 1, pageSize: 20 }, signal);
  await getClassroom(testClassroom.id, signal);
  const request = { number: '0101', name: null, floor: 0, description: null };
  await saveClassroom({ kind: 'create', request }, signal);
  await saveClassroom({ kind: 'update', id: testClassroom.id, request }, signal);
  expect(mock.server.csrfCalls).toBe(2);
  const calls = mock.transport.mock.calls.map(([config]) => config);
  expect(calls.every(config => config.signal === signal)).toBe(true);
  expect(calls.filter(config => config.method !== 'get').map(config => config.headers?.['X-CSRF-TOKEN'])).toEqual(['user-csrf', 'user-csrf']);
});

it.each([400, 401, 403, 404, 409, 500])('maps HTTP %i without exposing internal response details', async status => {
  const mock = mockClassroomsServer();
  mock.classrooms.error = httpError(status, 'private backend details');
  let caught: unknown;
  try { await listClassrooms({ page: 1, pageSize: 20 }, new AbortController().signal); }
  catch (error) { caught = error; }
  expect(caught).toBeInstanceOf(ClassroomsApiError);
  expect(classroomsErrorMessage(caught)).not.toContain('private backend details');
  expect(caught).not.toHaveProperty('response');
  expect(caught).not.toHaveProperty('config');
});
