import assert from 'node:assert/strict'
import {identify,split} from '../engine/download.mjs'
import {albumResult} from '../engine/share.mjs'
globalThis.fetch=()=>{throw Error('This test must not use the network.')}
const urls=[
 ['dy','https://www.douyin.com/video/1234567890123456789'],
 ['yt','https://youtu.be/abcdefghijk'],
 ['bili','https://www.bilibili.com/video/BV1234567890?p=2'],
 ['xhs','https://www.xiaohongshu.com/explore/1234567890abcdef12345678']
]
assert.equal(split(urls.map(([k,url])=>k+' '+url+'。').join('\n')).length,4)
for(const [kind,url] of urls)assert.equal((await identify(url)).kind,kind)
await assert.rejects(()=>identify('https://youtube.com.example.org/watch?v=abcdefghijk'))
const post=await identify(urls[3][1])
const album={title:'Demo',images:['one','two']}
for(const approval of [undefined,'xhs:000000000000000000000000:2','xhs:'+post.id+':1']){
 const result=await albumResult(post,album,'unused',approval)
 assert.equal(result.status,'needs_confirmation')
 assert.equal(result.count,2)
}
console.log('PASS offline platform routing and per-post image consent')
