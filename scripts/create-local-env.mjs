import { randomBytes } from 'node:crypto';
import { writeFileSync } from 'node:fs';

try {
  writeFileSync(new URL('../.env', import.meta.url),
    `POSTGRES_DB=schoolcrm\nPOSTGRES_USER=schoolcrm\nPOSTGRES_PASSWORD=${randomBytes(32).toString('hex')}\nWEB_PORT=8080\n`,
    { flag: 'wx', mode: 0o600 });
  console.log('Создан локальный .env со случайным паролем. Секреты не выводятся.');
} catch (error) {
  if (error.code !== 'EEXIST') throw error;
  console.log('Файл .env уже существует и оставлен без изменений.');
}
