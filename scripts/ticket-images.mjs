import { deflateSync } from 'node:zlib';

// Safe generated 1x1 images, shared by disposable HTTP/browser checks; no real uploads in Git.
function chunk(type, data) {
  const bytes = Buffer.concat([Buffer.from(type), data]); let crc = 0xffffffff;
  for (const byte of bytes) { crc ^= byte; for (let i=0;i<8;i++) crc=(crc>>>1)^((crc&1)?0xedb88320:0); }
  const length=Buffer.alloc(4); length.writeUInt32BE(data.length); const checksum=Buffer.alloc(4); checksum.writeUInt32BE((~crc)>>>0);
  return Buffer.concat([length,bytes,checksum]);
}
export function syntheticPng(size) {
  const parts=[Buffer.from([137,80,78,71,13,10,26,10]),chunk('IHDR',Buffer.from([0,0,0,1,0,0,0,1,8,2,0,0,0])),chunk('IDAT',deflateSync(Buffer.from([0,20,30,40])))];
  if(size) parts.push(chunk('paDd',Buffer.alloc(size-parts.reduce((total,part)=>total+part.length,0)-24)));
  return Buffer.concat([...parts,chunk('IEND',Buffer.alloc(0))]);
}
export function syntheticJpeg() {
  const parts=[Buffer.from([0xff,0xd8])];
  const segment=(marker,data)=>{ const length=Buffer.alloc(2); length.writeUInt16BE(data.length+2); parts.push(Buffer.from([0xff,marker]),length,Buffer.from(data)); };
  segment(0xdb,[0,...Array(64).fill(1)]); segment(0xc0,[8,0,1,0,1,1,1,0x11,0]);
  segment(0xc4,[0,1,...Array(15).fill(0),0]); segment(0xc4,[0x10,1,...Array(15).fill(0),0]); segment(0xda,[1,1,0,0,63,0]);
  return Buffer.concat([...parts,Buffer.from([0x3f,0xff,0xd9])]);
}
