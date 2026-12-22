"""Writes every section in sections.txt. Overwrites it, so carry over any changes made in the map editor first."""
import os
import random
OUT=[]
def g(v): return f"{round(v*10)/10:g}"
class S:
    def __init__(s,id,d,name): s.id,s.d,s.name=id,d,name; s.p=[]; s.dec=[]; s.x=s.y=s.z=0; s.r=random.Random(id)
    def add(s,kind,w,l,gap=3.5,dy=0,x=None,item=False,stay=False):
        x=s.x if x is None else x; z=s.z+gap; y=s.y+dy
        s.p.append(f"piece {kind} {g(x)} {g(y)} {g(z+l/2)} {w} {l}"+(" item" if item else ""))
        if not stay: s.x,s.y,s.z=x,y,z+l
        return s
    def isl(s,w,l,gap=4,dy=0,x=None,hills=0,item=True):
        """A big grass island: trees round the edge, and hills either side of a clear middle. Pick-ups sit on the hills."""
        s.add('solid',w,l,gap,dy,x); X,Y,Z=s.x,s.y,s.z-l
        for side in (-1,1):
            for _ in range(max(2,l//12)):
                m=s.r.choice(['tree_round','tree_pine','tree_round','rocks']); k=s.r.choice([2,2.5,3,3.5]) if m!='rocks' else s.r.choice([2,3])
                s.dec.append(f"decor {m} {g(X+side*(w/2-2))} {g(Y)} {g(round(2*(Z+s.r.uniform(3,l-3)))/2)} {s.r.randrange(0,360,15)-180} {k:g}")
        spots=[(sd,i) for i in range(max(1,l//16)) for sd in (-1,1)]; s.r.shuffle(spots)
        for n,(sd,i) in enumerate(spots[:hills]):
            hw,hl=s.r.choice([(10,10),(8,12),(12,8)]); cell=l/max(1,l//16)
            hx=round(X+sd*max(5+hw/2,w/2-5-hw/2)); hz=round(Z+min(cell*(i+.5),l-10-hl/2))
            s.p.append(f"piece solid {hx} {g(Y+1.2)} {hz} {hw} {hl}"+(" item" if item and n%2 else ""))
            if n%2==0: s.p.append(f"piece solid {hx} {g(Y+2.4)} {hz} 6 6"+(" item" if item else ""))
        return s
    def wall(s,x,z,l,up=7,h=10):
        s.p.append(f"wall {g(x)} {g(s.y+up)} {g(s.z+z+l/2)} 1 {l} {h}"); return s
    def chain(s,xs,n):
        """n overlapping walls on alternate sides at each x. The next island goes 12n + 6 further on."""
        for k,x in enumerate(xs):
            for i in range(n): s.wall(x+(2 if (i+k)%2==0 else -2),1+12*i,16,7+2*i,10+2*i)
        return 12*n+6
    def field(s,rows,cols,t,gap,drop=0):
        """A floor of crumbling tiles with holes. The first and last rows and one winding path are always whole."""
        keep=cols//2
        for r in range(rows):
            keep=max(0,min(cols-1,keep+s.r.choice((-1,0,1))))
            for c in range(cols):
                if r and abs(c-keep)>1 and s.r.random()<drop: continue
                s.add('crumbling',t,t,gap if r else 3.5,0,(c-(cols-1)/2)*(t+min(gap,2)),stay=True)
            s.z+=(gap if r else 3.5)+t
        s.x=0; return s
    def end(s,gap=4,dy=0,x=None):
        OUT.append("\n".join([f"section {s.id} {s.d} {s.name}"]+s.p+s.dec+[f"exit {g(s.x if x is None else x)} {g(s.y+dy)} {g(s.z+gap)}"]))

m=S('meadow_mile',1,'Meadow Mile')
m.isl(44,40,3,hills=3); z=m.z
for i in range(3): m.add('solid',14,16,4,0,-18)                      # left: wide and flat
m.z=z
for i in range(4): m.add('solid',10,10,4,1 if i<2 else -1,18,item=i==1) # right: over the hills
m.z=z; m.y=0; m.add('crumbling',8,8,3.5,0,0); m.add('crumbling',8,8,3.5,0,0,item=True); m.add('crumbling',8,8,3.5,0,0); m.chain((0,),1)
m.z=z+60; m.y=0; m.isl(56,44,4,0,0,hills=4)
m.chain((-14,14),2); m.add('solid',12,34,4); m.isl(48,36,4,hills=3); m.end()

m=S('giant_steps',1,'Giant Steps')
for i in range(8): m.add('solid',36,10,0 if i else 1,1.4,item=i==4)
m.isl(44,34,0,hills=2)
m.isl(28,26,6,-5,-8); m.isl(28,26,6,-5,8)
for i in range(6): m.add('solid',28,8,0 if i else 3.5,1.4,0)
m.field(3,4,8,2); m.isl(44,30,6,-3,0,hills=2); m.end(5,-2)

m=S('downhill_dash',1,'Downhill Dash')
for i,x in enumerate((0,12,-4,-16,0,14,0)):
    m.isl(36 if i%2 else 30,34,6 if i else 2,-4 if i else -1,x,hills=i%3)
    if i in(1,4): m.wall(x-15,1,18,5,10)
m.end(6,-3)

m=S('wall_street',1,'Wall Street')
m.isl(44,30,3,hills=2)
z=m.z; m.chain((-14,14),1)
for i in range(2): m.add('solid',6,6,3.5,0,0)
m.z=z; m.isl(50,34,19,0,0,hills=2)
z=m.z; d=m.chain((-16,0,16),2); m.isl(50,34,d,0,0,hills=4)
d=m.chain((-12,12),2); m.isl(44,30,d,0,0,hills=2)
m.chain((-12,0,12),1); m.isl(44,26,19,0,0); m.end()

m=S('hammer_heights',2,'Hammer Heights')
m.add('hammer',20,24,3); m.add('hammer',20,24,4,.5); m.isl(44,30,4,0,hills=2)
z=m.z
m.add('hammer',14,18,4,0,-14); m.add('hammer',14,18,4,0,-14); m.z=z; m.y-=0
m.add('hammer',14,18,4,0,14); m.add('hammer',14,18,4,0,14); m.isl(50,32,4,0,0,hills=4)
m.wall(-15,-1,20); m.wall(15,-1,20)
m.add('hammer',26,28,4); m.add('hammer',26,28,0); m.isl(40,28,4,.5,hills=2)
m.add('hammer',12,16,4); m.add('hammer',12,16,0); m.end()

m=S('crumble_fields',2,'Crumble Fields')
m.field(9,5,6,1.5,.4); m.isl(46,32,3.5,.5,hills=3)
m.field(9,5,6,2.5,.5); m.isl(46,32,3.5,.5,hills=3)
z=m.z; m.chain((-14,14),4)
for i in range(4): m.add('crumbling',8,8,4,0,0)
m.z=z+54; m.isl(44,28,0,0,0,hills=2); m.end()

m=S('ferry_crossing',2,'Ferry Crossing')
z=m.z
for x in (-13,13):
    m.z=z; m.y=0
    for i in range(5): m.add('sliding',12,10,3.5,0,x)
m.isl(52,36,3.5,.5,0,hills=4)
z=m.z; m.chain((16,),4)
for i in range(4): m.add('sliding',10,10,3.8,0,-12)
m.z=z+54; m.isl(52,34,0,0,0,hills=3)
for i in range(5): m.add('sliding',16,8,4,.5,0)
m.isl(40,26,4,0,0); m.end()

m=S('canyon_run',2,'Canyon Run')
m.isl(40,26,3); d=m.chain((-10,10),4); m.isl(46,32,d,0,0,hills=3)
m.add('solid',12,12,5,-4,-12); m.add('solid',12,12,4,1,-12); d=m.chain((-12,),3); m.isl(46,32,d,-3,-6,hills=3)
d=m.chain((-16,4),3); m.isl(46,30,d,0,0,hills=2); m.end()

m=S('windmill_ridge',2,'Windmill Ridge')
m.add('fan',20,36,3); m.add('fan',20,36,4,.5); m.isl(46,32,4,hills=3)
z=m.z; m.chain((-13,13),2); m.isl(30,24,30,0,0)
z=m.z; m.add('fan',14,40,4,0,-14); m.z=z; m.add('fan',14,40,4,0,14); m.isl(50,32,4,0,0,hills=4)
m.add('fan',16,36,4,-1); m.end()

m=S('skyscraper',3,'Skyscraper')
xs=(0,9,0,-9,0,9,0,-9,0,0)
for i,x in enumerate(xs): m.add('crumbling' if i==8 else 'solid',10,10,2.5 if i else 1,1.4,x,item=i==4)
m.isl(28,18,3,1.4,0)
d=m.chain((-7,7),3); m.isl(26,18,d,0,0)
for i,x in enumerate((-9,0,0,9,0,0)): m.add('sliding' if i in(2,5) else 'solid',10,10,2.5,1.4,x,item=i==3)
m.isl(28,20,4,1,0)
m.isl(36,28,8.5,-10,0,hills=1); m.isl(44,30,8.5,-10,0,hills=2); m.end(6,-4)

m=S('leap_of_faith',3,'Leap of Faith')
m.isl(20,18,2,1); m.isl(24,24,8.5,-10); m.add('solid',12,12,4.5,0,0)
d=m.chain((0,),3); m.isl(24,24,d,-3,0)
m.isl(26,24,9,-12,0); m.field(4,3,7,3.5,.5); m.isl(30,26,8,-9,0,hills=1)
d=m.chain((-8,8),2); m.isl(30,24,d+1,-6,0); m.isl(40,28,9,-12,0,hills=2); m.end(8.5,-9)

m=S('grand_finale',3,'Grand Finale')
m.add('hammer',22,26,3)
for i in range(3): m.add('sliding',12,10,4,.5 if i else 0)
m.isl(40,28,4,hills=2)
d=m.chain((-10,10),4); m.add('fan',18,34,d,0,0)
m.field(6,4,6,2.5,.5); m.isl(44,30,3.5,.5,0,hills=3)
m.add('hammer',26,30,4); d=m.chain((-8,8),2); m.isl(40,24,d,0,0); m.end()

p=os.path.join(os.path.dirname(os.path.abspath(__file__)),'../core/Runtime/Resources/sections.txt'); s=open(p).read(); head=s[:s.index('\nsection ')]
open(p,'w').write(head+"\n"+"\n\n".join(OUT)+"\n")
