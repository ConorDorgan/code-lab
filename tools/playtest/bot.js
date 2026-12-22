// Whether to stand just short of this platform's hammer for now, because running on would mean being hit.
window.swingAhead=g=>{const p=g.standing,k=R.hammerScale(p.w),r=k+.6,far=p.z-g.pos.z;if(p.kind!=='hammer'||far<r+.1||far>r+1.8)return false;
for(let t=0,z=far;z>-r;t+=.03,z-=.03*Math.min(8,g.motor.v.z+60*t)){const a=R.hammerSwing(g.time+t,p.phase,p.w),l=2.9*k;if(Math.hypot(g.pos.x-p.x-Math.sin(a)*l,.75-4*k+Math.cos(a)*l,z)<r)return true}return false};
window.bot=(limit)=>{const g=editor.play,route=window.ROUTE||editor.result.route;editor.stage.renderer.setAnimationLoop(null);g.look.yaw=0;let k=0,falls={},runs=0,ls='',t0=0;
const cl=(v,a,b)=>a>b?(a+b)/2:Math.max(a,Math.min(b,v));
for(let i=0;i<60*limit&&!g.done;i++){const m=g.motor,on=m.state==='WallRunning';let here=null;
 if(g.standing){here=g.standing.phase-1;const j=route.findIndex((s,q)=>!s.axis&&s.piece===here);if(j>=0)k=j}
 else if(on){const j=route.findIndex((s,q)=>q>k&&s.axis);if(ls!=='WallRunning'){runs++;const w=route.findIndex((s,q)=>q>=k&&s.axis&&Math.abs(s.x[0]-g.pos.x)<.7&&g.pos.z>=s.z[0]-1&&g.pos.z<=s.z[1]+1);if(w>=0)k=w}}
 ls=m.state;const next=route[Math.min(k+1,route.length-1)],cur=route[k],np=g.platforms[next.piece+1];let tx,tz;const M=next.x[1]-next.x[0]>9?3.5:1.2;const ox=next.axis?0:np.kind==='sliding'&&window.R?R.slideOffset(g.time+(g.standing?.9:Math.max(0,Math.min(.9,(next.z[0]+2-g.pos.z)/8))),np.phase,np.w):np.x-np.homeX;
 if(next.axis){tx=next.x[0]+next.side*.3;tz=Math.max(g.pos.z+3,next.z[0]+2)}else{tx=cl(g.pos.x+(m.v.x+(window.WIND||0))*.15,next.x[0]+ox+M,next.x[1]+ox-M);tz=cl(g.pos.z,next.z[0]+1.5,next.z[1]-1)}
 let dx=tx-g.pos.x,dz=tz-g.pos.z;if(g.standing&&next.axis){const front=cur.z[1]-g.pos.z;if(Math.abs(dx)>1.5&&front<4&&Math.abs(dx)<(cur.x[1]-cur.x[0]))dz=.2}
 dz=Math.max(-1,Math.min(1,dz));if(g.standing&&next.axis){const e=.8,lo=cur.x[0]+ox+e,hi=cur.x[1]+ox-e;if(cur.z[1]-g.pos.z>1){dx=Math.max(lo,Math.min(hi,tx))-g.pos.x}}if(np.kind==='fan'||(g.standing||{}).kind==='fan')dx=Math.max(-1,Math.min(1,dx));else dz=tz-g.pos.z;if(g.standing&&next.axis){const f=cur.z[1]-g.pos.z;dz=Math.abs(dx)>.6&&f<Math.abs(dx)+3?(f<1.5?-.5:0):1}const l=Math.max(1,Math.hypot(dx,dz));g.stick={x:dx/l,y:dz/l};if(next.axis&&!g.standing)g.stick={x:Math.max(-.7,Math.min(.7,dx*1.2)),y:.7};
 if(on){g.stick={x:0,y:1};const end=cur.z[1]+0-g.pos.z,ahead=next.z[0]-g.pos.z;if((next.axis?ahead<.5:ahead<4)&&m.time>.25||m.time>1.7||end<.7){const room=next.axis?9:cur.side>0?next.x[1]-cur.x[0]:cur.x[0]-next.x[0];if(room>=5)g.press('jump')}}
 g.keys.clear();g.keys.add('jump');
 if(g.standing){const p=g.standing,nx=g.pos.x+(m.v.x+(window.WIND||0))*.05,nz=g.pos.z+m.v.z*.05,wall=!next.axis&&next.y-p.y>.3&&Math.hypot(tx-g.pos.x,tz-g.pos.z)<2.8;if(Math.abs(nx-p.x)>p.w/2||Math.abs(nz-p.z)>p.l/2||wall)g.press('jump')}
 const wait=g.standing&&window.R&&swingAhead(g);if(wait){g.stick={x:0,y:0};g.pressed.jump=false}
 if(!wait&&g.standing&&Math.hypot(m.v.x,m.v.z)<3){if(++t0>12){g.press('jump');t0=0}}else t0=0;const f=g.falling;g.tick();if(g.falling&&!f){const n=(route[k].piece)+'>'+next.piece+(next.axis?'w':'');falls[n]=(falls[n]||0)+1}}
return {done:!!g.done,t:+g.clock.toFixed(1),wallRuns:runs,falls,k:k+'/'+(route.length-1)}};
