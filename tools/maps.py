"""Writes every section in sections.txt. Overwrites it, so carry over any changes made in the map editor first."""
import os
import random
OUT=[]
def g(v): return f"{round(v*10)/10:g}"
class S:
    def __init__(s,id,d,name,roll=''): s.id,s.d,s.name=id,d,name; s.p=[]; s.dec=[]; s.x=s.y=s.z=0; s.r=random.Random(id+roll)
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
    def hop(s,kind,n,w,l,gap,dy=0,xs=(0,),item=None):
        """n platforms in a row, stepping through the x offsets in xs."""
        x=s.x
        for i in range(n): s.add(kind,w,l,gap,dy,x+xs[i%len(xs)],item==i)
        s.x=x; return s
    def ways(s,*ways,dy=0):
        """Different ways across, all starting from the same edge. Leaves off where the furthest one ends, in the middle, dy higher."""
        x,y,z=s.x,s.y,s.z; ends=[]
        for way in ways: s.x,s.y,s.z=x,y,z; way(); ends.append(s.z)
        s.x,s.y,s.z=x,y+dy,max(ends); return s
    def end(s,gap=4,dy=0,x=None):
        OUT.append("\n".join([f"section {s.id} {s.d} {s.name}"]+s.p+s.dec+[f"exit {g(s.x if x is None else x)} {g(s.y+dy)} {g(s.z+gap)}"]))

# Difficulty 1: a decent player fails about once every two of these, 2: twice in three, 3: once each. difficulty.mjs measures it.

m=S('meadow_mile',1,'Meadow Mile')
m.isl(44,40,3,hills=3)
m.ways(lambda: m.hop('solid',3,10,16,4.5,0,(-18,)),                                  # wide and flat, but furthest round
       lambda: [m.hop('solid',2,8,8,4.2,1,(18,),1), m.hop('solid',2,8,8,5,-1,(18,))],  # over the hills, for a box
       lambda: [m.hop('crumbling',3,6,6,4,0,(0,),1), m.chain((0,),1), m.add('solid',6,6,18)]) # straight on, then along the wall
m.isl(56,44,4,hills=4)
m.ways(lambda: m.chain((-16,16),3), lambda: m.hop('hammer',3,8,10,3.8)); m.isl(48,36,3.5,hills=3)
m.hop('crumbling',4,5,5,4.2,0,(-3,0,3,0)); m.end()

m=S('giant_steps',1,'Giant Steps','1')
for i in range(4): m.add('solid',20,10,0 if i else 1,1.4)
m.hop('solid',4,6,6,3,1.4,(-3,3),2)
m.isl(44,34,3,hills=2)
m.isl(28,26,6,-5,-8); m.isl(28,26,6,-5,8); m.x=0
m.ways(lambda: [m.add('solid',12,8,0 if i else 3.5,1.4,-9) for i in range(6)], lambda: m.hop('crumbling',6,6,6,2.6,1.4,(9,),3),dy=8.4) # stairs, or quicker tiles
m.field(4,4,6,3.5,.6); m.isl(44,30,6,-3,0,hills=2); m.hop('solid',3,5,5,4.8,-1,(3,-3)); m.end(5,-2)

m=S('downhill_dash',1,'Downhill Dash')
m.isl(30,34,2,-1); m.isl(36,34,6,-4,12,hills=2); m.wall(-3,1,18,5,10)
m.hop('solid',4,6,6,5.8,-2,(-6,-10,-6,-10),2); m.isl(36,34,6,-4,-14,hills=1)
m.add('dogs',24,30,6,-4,-2); m.isl(36,34,3,-1,10,hills=2)
m.hop('crumbling',3,6,6,5.8,-2,(-5,-9,-5)); m.isl(30,30,6,-4,0); m.end(6,-3)

m=S('wall_street',1,'Wall Street')
m.isl(44,30,3,hills=2)
m.ways(lambda: m.chain((-14,14),1), lambda: m.hop('crumbling',2,6,6,3.5,0,(0,),1)); m.isl(50,34,4,hills=2)
d=m.chain((-16,0,16),3); m.isl(50,34,d,hills=4)
d=m.chain((-12,12),2); m.isl(44,30,d,hills=2)
d=m.chain((-12,0,12),2); m.isl(44,26,d); m.end()

m=S('postmans_run',1,"Postman's Run")
m.isl(40,30,3,hills=2); m.add('dogs',20,24,4); m.isl(44,30,3,hills=2)
m.ways(lambda: m.add('dogs',22,38,4,0,-13), lambda: [m.hop('solid',2,6,6,4.5,0,(12,)), m.hop('crumbling',2,6,6,4.5,0,(12,),0)]) # through the yard, or over the drop beside it
m.isl(50,34,3,hills=3)
m.hop('solid',4,6,6,4.2,0,(-4,0,4,0),1); m.isl(36,24,4.5,hills=1)
d=m.chain((-8,8),2); m.isl(36,24,d); m.end()

m=S('hammer_heights',2,'Hammer Heights')
m.add('hammer',12,16,3); m.add('hammer',12,16,4,.5); m.isl(44,30,4,hills=2)
m.ways(lambda: m.hop('hammer',2,14,18,4,0,(-14,)), lambda: m.hop('hammer',3,8,12,3.5,0,(14,),1)); m.isl(50,32,4,hills=4) # two big slow ones, or three small quick ones
m.ways(lambda: m.chain((-14,14),4), lambda: m.hop('hammer',3,10,14,4)); m.isl(40,28,4,hills=2) # along the walls, or under the hammers
m.add('hammer',8,12,4.5); m.add('crumbling',5,5,4.2); m.add('hammer',8,10,4.2); m.add('crumbling',5,5,4.2); m.add('hammer',8,10,4.2); m.end()

m=S('crumble_fields',2,'Crumble Fields','1')
m.field(9,5,6,2.4,.58); m.isl(46,32,3.5,.5,hills=3)
m.field(9,5,5,3.5,.65); m.isl(46,32,3.5,.5,hills=3)
m.ways(lambda: m.chain((-14,14),4), lambda: m.hop('crumbling',5,5,5,4.5,0,(-2,2),2)); m.isl(44,28,4,hills=2); m.end()

m=S('ferry_crossing',2,'Ferry Crossing')
m.ways(lambda: m.hop('sliding',5,12,10,3.8,0,(-13,)), lambda: m.hop('sliding',5,8,8,5,0,(13,),2)) # big rafts, or small quick ones with a box
m.isl(52,36,3.5,.5,hills=4)
m.ways(lambda: m.chain((16,),4), lambda: m.hop('sliding',4,8,8,4.8,0,(-12,))); m.isl(52,34,4,hills=3)
for i in range(3): m.add('sliding',8,8,4.8,.4); m.add('hammer',8,10,4.8)
m.isl(40,26,4); m.end()

m=S('canyon_run',2,'Canyon Run')
m.isl(40,26,3)
def floor(): # miss the walls and you land with the dogs, then have to climb out
    m.add('dogs',30,34,1,-6)
    for i in range(4): m.add('solid',22,6,0,1.4)
m.ways(floor, lambda: m.chain((-7,7),4)); m.isl(46,32,1,hills=3)
m.add('solid',8,8,5.5,-4,-10); m.add('solid',6,6,4.2,1,-14); d=m.chain((-12,),3); m.isl(46,32,d,-3,-6,hills=3)
d=m.chain((-16,4),3); m.isl(46,30,d,0,0,hills=2); m.hop('crumbling',4,5,5,4.5,0,(-3,3)); m.end()

m=S('windmill_ridge',2,'Windmill Ridge')
m.add('fan',12,24,3); m.hop('crumbling',3,5,5,4.4,0,(-3,3)); m.add('fan',12,24,4,.5); m.isl(46,32,4,hills=3)
d=m.chain((-13,13),2); m.isl(30,24,d)
m.ways(lambda: m.hop('fan',2,14,20,4.5,0,(-14,)), lambda: m.hop('fan',3,6,12,4.8,0,(14,),1)); m.isl(50,32,4,hills=4)
m.add('fan',10,18,4.5,-1); m.add('hammer',8,10,4.5); m.add('fan',10,18,4.5); m.add('hammer',8,10,4.5); m.end(4.5)

m=S('skyscraper',3,'Skyscraper')
for i,x in enumerate((0,5,0,-5,0,5,0,-5,0)): m.add('crumbling' if i in(3,5,7) else 'solid',6 if i>1 else 10,6 if i>1 else 10,2.8 if i else 1,1.4,x,item=i==4)
m.isl(28,18,3,1.4,0)
d=m.chain((-7,7),3); m.isl(20,16,d)
for i,x in enumerate((-5,0,0,5,0,0)): m.add('sliding' if i in(2,5) else 'crumbling' if i==3 else 'solid',*((8,8) if i in(2,5) else (6,6)),2.8,1.4,x,item=i==3)
m.isl(28,20,4,1,0); m.add('hammer',8,12,4.2); m.add('hammer',8,10,4.2)
m.add('solid',8,8,7.5,-5,4); m.add('solid',8,8,7.5,-5,-4); m.isl(44,30,8.5,-10,0,hills=2); m.hop('crumbling',5,5,5,4.8,-.5,(-3,0,3,0),1); m.end(6,-3)

m=S('leap_of_faith',3,'Leap of Faith')
m.isl(20,18,2,1); m.isl(20,18,8.5,-10); m.hop('solid',3,6,6,4.8,0,(-3,3))
d=m.chain((0,),3); m.isl(24,24,d,-3)
m.add('solid',8,8,7.5,-6,-5); m.isl(24,20,7.5,-6,0); m.field(7,4,5,3.9,.7); m.isl(30,26,8,-9,0,hills=1)
d=m.chain((-8,8),2); m.isl(30,24,d+1,-6,0); m.add('solid',8,8,8,-7,5); m.isl(36,28,8,-7,0,hills=2); m.hop('hammer',2,8,10,5.5,-2); m.hop('crumbling',3,5,5,5.6,-1,(3,-3,0)); m.end(8,-7)

m=S('clockwork',3,'Clockwork')
for i in range(3): m.add('sliding',8,8,4.6,.4 if i else 0); m.add('hammer',8,10,4.6)
m.isl(40,30,4,hills=2)
m.ways(lambda: m.hop('sliding',4,8,8,5,0,(-12,),1), lambda: m.hop('hammer',4,12,12,.1,0,(12,))); m.isl(46,30,4,hills=3) # ride the rafts, or run the row of hammers
d=m.chain((-9,9),2); m.isl(30,22,d); m.hop('hammer',2,8,12,4.5); m.hop('crumbling',4,5,5,4.4,0,(-3,0,3,0),2); m.isl(36,24,4.5)
for i in range(2): m.add('sliding',8,8,4.6); m.add('hammer',8,10,4.4)
m.end()

m=S('dog_park',3,'Dog Park')
m.isl(44,30,3,hills=2)
m.ways(lambda: m.add('dogs',36,46,4), lambda: m.hop('crumbling',4,6,6,4.4,0,(24,),1), lambda: m.chain((-22,),4)) # past the lot of them, or round the edge
m.isl(50,32,3,hills=4)
m.add('sliding',12,10,4.5); m.add('dogs',22,30,4.5,-1); m.isl(40,26,3,hills=2)
m.ways(lambda: m.chain((-10,10),3), lambda: m.hop('hammer',2,8,12,4.5)); m.isl(40,26,5); m.hop('crumbling',4,5,5,4.4,0,(-3,0,3,0),1); m.end()

# Made in the map editor and kept as it was drawn, apart from what docs or the commit say. Change it here from now on.
OUT.append("""section grand_finale 3 Grand Finale
piece hammer 0 0 16 22 26
piece sliding 0 0 38 12 10
piece sliding 0 0.5 52 12 10
piece sliding 0 1 66 12 10
piece solid 0 1 89 40 28
piece solid -10 2.2 88 10 10
piece solid -10 3.4 88 6 6 item
piece solid 11 2.2 89 12 8 item
wall -8 8 112 1 16 10
wall -12 10 124 1 16 12
wall -8 12 136 1 16 14
wall -12 14 148 1 16 16
wall 8 8 112 1 16 10
wall 12 10 124 1 16 12
wall 8 12 136 1 16 14
wall 12 14 148 1 16 16
piece fan 0 1 174 18 34
piece crumbling -12 1 197.5 6 6
piece crumbling -4 1 197.5 6 6
piece crumbling 4 1 197.5 6 6
piece crumbling 12 1 197.5 6 6
piece crumbling -12 1 206 6 6
piece crumbling -4 1 206 6 6
piece crumbling -12 1 214.5 6 6
piece crumbling -4 1 214.5 6 6
piece crumbling 4 1 214.5 6 6
piece crumbling 12 1 214.5 6 6
piece crumbling -12 1 223 6 6
piece crumbling -4 1 223 6 6
piece crumbling 4 1 223 6 6
piece crumbling -12 1 231.5 6 6
piece crumbling -4 1 231.5 6 6
piece crumbling 4 1 231.5 6 6
piece crumbling 12 1 231.5 6 6
piece crumbling -12 1 240 6 6
piece crumbling -4 1 240 6 6
piece crumbling 4 1 240 6 6
piece crumbling 12 1 240 6 6
piece hammer 0 1.5 295.5 26 30
wall -6 8.5 319.5 1 16 10
wall -10 10.5 331.5 1 16 12
wall 6 8.5 319.5 1 16 10
wall 10 10.5 331.5 1 16 12
piece solid 0 1.5 352.5 40 24
piece dogs 0.5 1.5 388.5 30 40
piece sliding 0.5 1.5 253.5 12 12
piece sliding 3 1.5 270 12 12
piece crumbling 0.5 1.5 415.5 8 8
decor tree_pine -18 1 89.5 -90 3.5
decor rocks -18 1 97 15 2
decor rocks 18 1 81 0 3
decor rocks 18 1 81.5 -90 3
decor rocks -18 1.5 358.5 90 2
decor tree_pine -18 1.5 354.5 45 2
decor rocks 18 1.5 357 75 3
decor tree_pine 18 1.5 345.5 90 2.5
exit 0 1.5 423.5""")

p=os.path.join(os.path.dirname(os.path.abspath(__file__)),'../core/Runtime/Resources/sections.txt'); s=open(p).read(); head=s[:s.index('\nsection ')]
open(p,'w').write(head+"\n"+"\n\n".join(OUT)+"\n")
