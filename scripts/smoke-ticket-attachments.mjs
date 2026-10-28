// Mutates only the named disposable fixture. Run smoke-tickets first for fictional accounts.
import assert from 'node:assert/strict';
import { readFile, writeFile } from 'node:fs/promises';
import { basename, dirname, join } from 'node:path';
import { syntheticJpeg, syntheticPng } from './ticket-images.mjs';
import http from 'node:http';

const base=new URL(process.env.SCHOOLCRM_URL??'http://localhost:18080'); const credentialsPath=process.env.SCHOOLCRM_TEST_CREDENTIALS;
assert.ok(credentialsPath && basename(credentialsPath)==='credentials.json' && basename(dirname(credentialsPath)).startsWith('schoolcrm-browser-'));
assert.ok(base.hostname==='localhost' && Number(base.port)>=1024 && base.port!=='8080');
const credentials=JSON.parse(await readFile(credentialsPath,'utf8')); const accounts=JSON.parse(await readFile(join(dirname(credentialsPath),'tickets-browser-credentials.json'),'utf8'));
class Browser {
  cookies=new Map();
  async request(path,expected,method='GET',body,csrf) {
    const binary=body instanceof FormData || body instanceof Uint8Array;
    const response=await fetch(new URL(path,base),{method,redirect:'manual',signal:AbortSignal.timeout(30000),headers:{
      Cookie:[...this.cookies].map(([k,v])=>`${k}=${v}`).join('; '), ...(!binary && body!==undefined?{'Content-Type':'application/json'}:{}), ...(csrf?{[csrf.headerName]:csrf.requestToken}:{})},
      body:body===undefined?undefined:binary?body:JSON.stringify(body)});
    for(const cookie of response.headers.getSetCookie()) { const pair=cookie.split(';')[0]; const i=pair.indexOf('='); this.cookies.set(pair.slice(0,i),pair.slice(i+1)); }
    if (Array.isArray(expected)) assert.ok(expected.includes(response.status), `${method} ${path}: ${response.status}`); else assert.equal(response.status,expected,`${method} ${path}`); return response;
  }
  async json(path,expected=200) { return (await this.request(path,expected)).json(); }
  async csrf() { return this.json('/api/auth/csrf'); }
  async write(path,body,expected=200,method='POST') { const response=await this.request(path,expected,method,body,await this.csrf()); return expected===204?null:response.json(); }
  async login(account) { await this.write('/api/auth/login',account); }
  async upload(id,bytes=syntheticPng(),name='Фото.png',type='image/png',expected=201,csrf) {
    const form=new FormData(); form.append('file',new Blob([bytes],{type}),name);
    return this.request(`/api/tickets/${id}/attachments`,expected,'POST',form,csrf??await this.csrf());
  }
}
const admin=new Browser(); await admin.login(credentials); const teacher=new Browser(); await teacher.login(accounts.teacher);
const other=new Browser(); await other.login(accounts.teacherManager); const manager=new Browser(); await manager.login(accounts.manager);
const ticket=await teacher.write('/api/tickets',{title:'Проверка фотографий Stage 4.4',description:'Только синтетические изображения',category:'Other'},201);
const path=`/api/tickets/${ticket.id}/attachments`; const before=await teacher.json(`/api/tickets/${ticket.id}`);
const png=syntheticPng(); const jpg=syntheticJpeg();
const a=await (await teacher.upload(ticket.id,jpg,'Фото.JPG','image/jpeg')).json(); const b=await (await teacher.upload(ticket.id,png,'Сеть.png')).json();
assert.equal(a.uploadedBy.id,b.uploadedBy.id); assert.equal(a.sizeBytes,jpg.length);
for(const browser of [teacher,admin]) {
  const list=await browser.json(path); assert.equal(list.length,2); assert.ok(list.every(file=>!('content' in file)));
  for(const [file,bytes] of [[a,jpg],[b,png]]) {
    const response=await browser.request(`${path}/${file.id}/download`,200);
    assert.equal(response.headers.get('content-type'),'application/octet-stream'); assert.equal(response.headers.get('cache-control'),'no-store'); assert.equal(response.headers.get('x-content-type-options'),'nosniff');
    assert.match(response.headers.get('content-disposition'),/^attachment;/); assert.match(response.headers.get('content-disposition'),/filename\*=/);
    assert.deepEqual(Buffer.from(await response.arrayBuffer()),bytes);
  }
}
for(const [browser,status] of [[other,404],[manager,403],[new Browser(),401]]) {
  await browser.request(path,status); await browser.request(`${path}/${a.id}/download`,status); await browser.upload(ticket.id,png,'Фото.png','image/png',status);
}
const form=new FormData(); form.append('file',new Blob([png],{type:'image/png'}),'Фото.png'); await teacher.request(path,400,'POST',form);
await teacher.request(path,400,'POST',form,{headerName:'X-CSRF-TOKEN',requestToken:'invalid'});
await teacher.request(path,400,'POST',form,await admin.csrf());
await teacher.request(path,415,'POST',{file:'fake'},await teacher.csrf());
for(const [bytes,name,type,status] of [[png,'a.svg','image/svg+xml',415],[jpg,'a.png','image/png',415],[png,'../a.png','image/png',400],[Buffer.alloc(0),'empty.png','image/png',400],[Buffer.alloc(10*1024*1024+1),'large.png','image/png',413]])
  await teacher.upload(ticket.id,bytes,name,type,status);
const oversized=await teacher.upload(ticket.id,Buffer.alloc(11*1024*1024),'request.png','image/png',413);
assert.ok(!(await oversized.text()).includes('Exception'));
// No Content-Length: exercise the actual byte counter through Caddy, then a broken connection.
const streamToken=await teacher.csrf();
const streamHeaders={Cookie:[...teacher.cookies].map(([k,v])=>`${k}=${v}`).join('; '),[streamToken.headerName]:streamToken.requestToken,'Content-Type':'multipart/form-data; boundary=stream-boundary'};
const prefix=Buffer.from('--stream-boundary\r\nContent-Disposition: form-data; name="file"; filename="stream.png"\r\nContent-Type: image/png\r\n\r\n');
const streamStatus=await new Promise((resolve,reject)=>{
  const request=http.request(new URL(path,base),{method:'POST',headers:streamHeaders},response=>{response.resume();response.on('end',()=>resolve(response.statusCode));});
  request.on('error',reject); request.write(prefix); request.write(Buffer.alloc(10*1024*1024+1)); request.end('\r\n--stream-boundary--\r\n');
});
assert.equal(streamStatus,413);
await new Promise(resolve=>{
  const request=http.request(new URL(path,base),{method:'POST',headers:streamHeaders}); request.on('error',()=>resolve());
  request.write(prefix); request.write(png); request.flushHeaders(); setTimeout(()=>{request.destroy();resolve();},100);
});
assert.equal((await teacher.json(path)).length,2);
await teacher.upload(ticket.id,syntheticPng(10*1024*1024),'Граница.png'); await admin.upload(ticket.id,png,'Admin.png');
const token=await teacher.csrf(); const parallel=await Promise.all([teacher.upload(ticket.id,png,'Первый.png','image/png',[201,409],token),teacher.upload(ticket.id,png,'Второй.png','image/png',[201,409],token)]);
assert.deepEqual(parallel.map(response=>response.status).sort(),[201,409]); assert.equal((await teacher.json(path)).length,5);
assert.deepEqual(await teacher.json(`/api/tickets/${ticket.id}`),before); assert.equal((await teacher.json(`/api/tickets/${ticket.id}/history`)).totalCount,1);
const updated=await admin.write(`/api/tickets/${ticket.id}/status`,{status:'InProgress',version:before.version},200,'PUT');
await admin.write(`/api/tickets/${ticket.id}/comments`,{text:'Проверены две фотографии.'},201);
assert.equal((await teacher.json(`/api/tickets/${ticket.id}/comments`)).totalCount,1); assert.equal((await teacher.json(`/api/tickets/${ticket.id}/history`)).totalCount,2);
assert.equal(updated.status,'InProgress');
const openapi=await admin.json('/api/openapi/v1.json'); assert.ok(openapi.paths['/api/tickets/{id}/attachments'].post); assert.ok(openapi.paths['/api/tickets/{id}/attachments/{attachmentId}/download'].get);
await teacher.write('/api/auth/logout',undefined,204); await teacher.request(`${path}/${a.id}/download`,401);
await writeFile(join(dirname(credentialsPath),'attachments-browser-state.json'),JSON.stringify({ticket,files:[a,b]}),{mode:0o600});
await writeFile(join(dirname(credentialsPath),'Фото.png'),png,{mode:0o600}); await writeFile(join(dirname(credentialsPath),'Фото.jpg'),jpg,{mode:0o600});
console.log('PASS attachments through Caddy: multipart/CSRF/RBAC/byte round-trip/headers/10MiB/413/concurrency/unchanged xmin+history/status+comments/logout/OpenAPI');
