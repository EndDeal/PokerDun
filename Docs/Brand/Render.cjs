// PokerDun - torn playing card. Each character is one pixel; dots are transparent.
'use strict';
const fs = require('node:fs');
const path = require('node:path');
const zlib = require('node:zlib');
const ink = {O:'211625',V:'56316c',P:'a267cd',R:'b53a43',S:'b68a6c',T:'e8c69a',W:'fff1cf',B:'261432'};
const original = [
  '................................',
  '.................OOOOO..........',
  '............OOOOOWWWWTO.........',
  '.......OOOOOWWWWWWWWWWTO........',
  '...OOOOWWWWWWWWWWSSSSWTO........',
  '..OWWWWWWWWWWSSSSWWWWSTO........',
  '..OWWWWWWSSSSWWWWWWWWSTO........',
  '..OWSSSSSWWWWWWWWWWTWSOO........',
  '..OSWSWRRWRRWWWWWWTTSOO.........',
  '...OWSWRRRRRWWWWWWTOOOVOO.......',
  '...OWSWWRRRWWWWTTOOOVVVVOO......',
  '...OWSWWWRWWTTOOOOVVVOOOOOO.....',
  '...OSWSWWWWTOOOVVOOOOOWWWOO.....',
  '....OWSWWTOOOVOOOOWWPPWWOOO.....',
  '....OWSWWWWTOOOOWWWPOPWWOO......',
  '....OWSWWTOOOOVOWWWPOPWOOVO.....',
  '....OSWSWTTTOOOOOPPPPPOOVVO.....',
  '.....OWSWTOOOOVVVVOOOOVVOOO.....',
  '.....OWSTOOOOVVOOOOOVOOSWSTO....',
  '.....OWSTOOOTTSSWWWWWWRWWSTO....',
  '.....OWWTWWWWWWWWWWWWRRRWSTO....',
  '......OSTWWWWWWWWWWWRRRRRWSTO...',
  '......OWTWWWWWWWWWWWRRWRRWSTO...',
  '......OWSWWWWWWWSWWWWWSSSSSTO...',
  '......OSWSTWWWWWWWSSSSWWWWWTO...',
  '.......OWSTTWWSSSSWWWWWWWWTSO...',
  '.......OWSSSSSWWWWWWWWWWTSSO....',
  '.......OSWSWWWWWWWWTSSSSSOO.....',
  '........OWWWWWTSSSSSOOOOO.......',
  '........OWTSSSSOOOOO............',
  '........OSOOOO..................',
  '................................',
];
const miniature = [
  '................',
  '......OOOOO.....',
  '.OOOOOWWWWTO....',
  '.OWWWWWWWTTO....',
  '.OTRRRWWTOO.....',
  '..OWRWWOOVOOO...',
  '..OWWOOOWPWWO...',
  '..OWTOWWPOPWO...',
  '..OWOOVPPVOOO...',
  '...OTOOTWWRWO...',
  '...OWWWWWRRRTO..',
  '....OWWWWWWWTO..',
  '....OTWWWTTTOO..',
  '....OTTTOOOO....',
  '....OTOO........',
  '................',
];

function tile(n,size=n,opaque=false) {
 const rows = size===16 ? miniature : original;
 const pad=(n-size)/2;
 if(!Number.isInteger(pad)||pad<0)throw Error('Invalid canvas');
 if(rows.some(row=>row.length!==rows.length))throw Error('Invalid source dimensions');
 const pixels=Array.from({length:n},()=>Array(n).fill(opaque?'B':'.'));
 for(let y=0;y<size;y++){
  const row=rows[Math.floor((y+0.5)*rows.length/size)];
  for(let x=0;x<size;x++){
   const p=row[Math.floor((x+0.5)*rows.length/size)];
   if(p==='.')continue;
   if(!ink[p])throw Error('Unknown colour '+p);
   pixels[pad+y][pad+x]=p;
  }
 }
 return {n,pixels};
}
function num(n){let b=Buffer.alloc(4);b.writeUInt32BE(n>>>0);return b}
function part(id,content){
 const bytes=Buffer.concat([Buffer.from(id),content]);
 let v=-1;
 for(const a of bytes){v^=a;for(let k=0;k<8;k++)v=v&1?(v>>>1)^0xedb88320:v>>>1}
 return Buffer.concat([num(content.length),bytes,num(~v)]);
}

function png({n,pixels},opaque=false){
 const channels=opaque?3:4, stride=1+n*channels;
 const scan=Buffer.alloc(stride*n);
 for(let y=0;y<n;y++)for(let x=0;x<n;x++){
  const p=pixels[y][x];
  if(p==='.') {
   if(opaque)throw Error('Unfilled background');
   continue;
  }
  scan.writeUIntBE(parseInt(ink[p]+(opaque?'':'ff'),16),y*stride+1+x*channels,channels);
 }
 return Buffer.concat([
  Buffer.from('89504e470d0a1a0a','hex'),
  part('IHDR',Buffer.concat([num(n),num(n),Buffer.from([8,opaque?2:6,0,0,0])])),
  part('IDAT',zlib.deflateSync(scan,{level:9})),
  part('IEND',Buffer.alloc(0))
 ]);
}

// Windows 32-bit BGRA bottom-up DIBs with DWORD aligned AND masks.
function dib(tile) {
 const n=tile.n,stride=Math.ceil(n/32)*4;
 const body=Buffer.alloc(40+n*n*4+n*stride);
 body.writeUInt32LE(40,0);body.writeUInt32LE(n,4);body.writeUInt32LE(2*n,8);
 body.writeUInt16LE(1,12);body.writeUInt16LE(32,14);body.writeUInt32LE(n*n*4,20);
 for(let row=0;row<n;row++)for(let x=0;x<n;x++){
  const p=tile.pixels[n-1-row][x];
  if(p==='.')body[40+n*n*4+row*stride+(x>>3)]|=128>>(x%8);
  else body.writeUInt32LE(parseInt('ff'+ink[p],16),40+4*(row*n+x));
 }
 return body;
}
function windows(){
 const sizes=[16,32,48,64,128,256];
 const head=Buffer.alloc(6+sizes.length*16),frames=[];
 head.writeUInt16LE(1,2);head.writeUInt16LE(sizes.length,4);
 let pos=head.length;
 sizes.forEach((n,i)=>{
  const img=n===256?png(tile(n)):dib(tile(n)),entry=6+i*16;
  head[entry]=head[entry+1]=n===256?0:n;
  head.writeUInt16LE(1,entry+4);head.writeUInt16LE(32,entry+6);
  head.writeUInt32LE(img.length,entry+8);head.writeUInt32LE(pos,entry+12);
  frames.push(img);pos+=img.length;
 });
 return Buffer.concat([head,...frames]);
}

function render(){
 return [
  ['PokerDun.png',png(tile(512))],
  ['PokerDun-32.png',png(tile(32))],
  ['PokerDun-16.png',png(tile(16))],
  ['PokerDun.ico',windows()],
  ['PokerDun-Mobile.png',png(tile(1024,896,true),true)],
  ['PokerDun-Mobile-512.png',png(tile(512,448,true),true)],
  ['PokerDun-Android-Background.png',png(tile(432,0,true),true)],
  ['PokerDun-Android-Foreground.png',png(tile(432,224))]
 ];
}
module.exports={render,tile,png};
if(require.main===module){
 const folder=path.resolve(process.argv[2]||'output');
 const files=render();
 fs.mkdirSync(folder,{recursive:true});
 for(const [name] of files)if(fs.existsSync(path.join(folder,name)))
  throw Error('Destination file already exists: '+name);
 for(const [name,b] of files)fs.writeFileSync(path.join(folder,name),b,{flag:'wx'});
}
