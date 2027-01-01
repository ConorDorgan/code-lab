"""Writes every section in sections.txt. Overwrites it, so carry over any changes made in the map editor first."""
import os
import random
OUT=[]
# How hard each is: how often a runner is knocked off in one go at it. tools/playtest/rate.mjs measures it, and a match plays them from the lowest up. Nobody sees it.
RATING={'clockwork':0.34, 'grand_finale':0.56, 'dog_park':0.62, 'skyscraper':1.61, 'bat_roost':1.99,
    'leap_of_faith':2.04, 'runaway_carts':2.69, 'hound_pits':2.89, 'howling_tunnels':3.01, 'magma_fields':3.17,
    'mushroom_hollow':3.26, 'crystal_cavern':3.51, 'bottomless_shaft':3.81, 'stalactite_smash':4.16, 'grinding_gears':5.27,
    'heart_of_the_mountain':5.74}
def g(v): return f"{round(v*10)/10:g}"
class S:
    def __init__(s,id,name,cave=(),roll=''): s.id,s.name,s.cave=id,name,cave; s.p=[]; s.dec=[]; s.x=s.y=s.z=0; s.r=random.Random(id+roll)
    def add(s,kind,w,l,gap=3.5,dy=0,x=None,item=False,stay=False):
        x=s.x if x is None else x; z=s.z+gap; y=s.y+dy
        s.p.append(f"piece {kind} {g(x)} {g(y)} {g(z+l/2)} {w} {l}"+(" item" if item else ""))
        if not stay: s.x,s.y,s.z=x,y,z+l
        return s
    def isl(s,w,l,gap=4,dy=0,x=None,hills=0,item=False):
        """A big island: scenery round the edge, and hills either side of a clear middle. A pick-up goes in the very middle, so only ask for one where the way runs through it."""
        s.add('solid',w,l,gap,dy,x,item); X,Y,Z=s.x,s.y,s.z-l
        for side in (-1,1):
            for _ in range(max(2,l//(8 if s.cave else 12))):
                m=s.r.choice(s.cave or ['tree_round','tree_pine','tree_round','rocks']); k=s.r.choice([2,2.5,3,3.5]) if m!='rocks' else s.r.choice([2,3])
                if s.cave: k=s.r.choice([1.6,2,2.4,2.8]) if m!='lantern' else 2
                s.dec.append(f"decor {m} {g(X+side*(w/2-2))} {g(Y)} {g(round(2*(Z+s.r.uniform(3,l-3)))/2)} {s.r.randrange(0,360,15)-180} {k:g}")
        spots=[(sd,i) for i in range(max(1,l//16)) for sd in (-1,1)]; s.r.shuffle(spots)
        for n,(sd,i) in enumerate(spots[:hills]):
            hw,hl=s.r.choice([(10,10),(8,12),(12,8)]); cell=l/max(1,l//16)
            hx=round(X+sd*max(5+hw/2,w/2-5-hw/2)); hz=round(Z+min(cell*(i+.5),l-10-hl/2))
            s.p.append(f"piece solid {hx} {g(Y+1.2)} {hz} {hw} {hl}")
            if n%2==0: s.p.append(f"piece solid {hx} {g(Y+2.4)} {hz} 6 6")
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
        r=RATING.get(s.id,1); d=1 if r<1 else 2 if r<2.5 else 3
        OUT.append("\n".join([f"section {s.id} {d} {s.name}",f"rating {r}"]+(["theme cave"] if s.cave else [])+s.p+s.dec+[f"exit {g(s.x if x is None else x)} {g(s.y+dy)} {g(s.z+gap)}"]))

# What knocks runners off however fast and springy they've become, by tools/playtest/rate.mjs: hammers close together, landing from a wall run on
# something that moves or falls, and small crumbling steps. Long gaps, fans and dogs are only hard for someone with no upgrades, so they're the filling.
# Every hard bit has an island before it, so a fall costs seconds. Boxes go where everyone lands: on steps in the way, just after the jump that earns them.

CRYSTAL,FUNGUS,MINE,DEEP=('crystals','crystals','crystal_pink','stalagmite'),('mushroom','mushrooms','mushrooms','stalagmite'),('lantern','stalagmite','mine_cart','rocks'),('stalagmite','stalagmite','crystal_pink','bones')
def pair(m,a,b,n=2,w=6,t=5,gap=4.6,item=None):
    """Hammer, then something that won't wait for you, n times."""
    for i in range(n): m.add(a,w,8,gap); m.add(b,t,t,gap,item=item==i)
def perch(m,n,kind,t,after,item=False,x=0):
    """Along n walls, and off the end of the last onto one small thing."""
    d=m.chain((x,),n); m.add(kind,t,t,d,0,x,item); m.x=0; return m

m=S('crystal_cavern','Crystal Cavern',CRYSTAL)
m.isl(28,18,3,item=True); m.hop('crumbling',5,4,4,4.3,0,(-3,2,-1,3),2); m.isl(30,20,4)
m.hop('hammer',4,8,8,.1); m.add('crumbling',5,5,4.4,item=True); m.isl(36,26,4,hills=2)
perch(m,2,'sliding',8,0); m.add('hammer',6,8,4.5); m.add('crumbling',5,5,4.3,item=True); m.isl(30,20,4.2)
m.ways(lambda: m.hop('crumbling',6,4,4,4.3,.4,(-10,-13),3), lambda: m.hop('hammer',4,7,7,2,.6,(9,),1),dy=2.4); m.isl(32,22,4); pair(m,'hammer','crumbling',2,6,4,item=0); m.end()

m=S('mushroom_hollow','Mushroom Hollow',FUNGUS)
m.hop('solid',5,5,5,3,1.3,(-3,0,3,0,-3),1); m.isl(28,18,3,1)
m.hop('hammer',3,6,9,3.5,1); m.add('crumbling',4,4,4,.6,item=True); m.isl(34,24,4,0,hills=2)
m.hop('sliding',3,7,5,4.3,.5); m.add('crumbling',4,4,4.3,item=True); m.add('hammer',6,8,4.4); m.isl(30,20,4.2)
perch(m,2,'crumbling',6,0,True); m.hop('solid',3,4,4,4.3,0,(-3,2)); m.isl(36,24,4,hills=2)
m.hop('hammer',4,8,8,.1,.2); m.add('solid',4,4,4.5,-1,item=True); m.hop('solid',2,5,5,4.5,-1,(-3,3)); m.end()

m=S('runaway_carts','Runaway Carts',MINE)
m.add('crumbling',4,12,3); m.add('sliding',6,6,4.5,item=True); m.add('hammer',6,8,4.6); m.isl(28,18,4)
m.hop('sliding',2,12,5,4.4); m.add('crumbling',5,5,4.3,item=True); m.hop('sliding',2,12,5,4.4); m.isl(34,24,4,hills=2)
m.ways(lambda: pair(m,'hammer','sliding',3,6,6,item=1), lambda: m.chain((15,),4)); m.isl(44,22,4)
perch(m,2,'sliding',8,0); perch(m,2,'sliding',8,0); m.add('crumbling',5,5,4.3,item=True); m.isl(30,20,4)
m.hop('hammer',3,8,6,4.4); m.add('crumbling',5,5,4.3,item=True); m.hop('sliding',2,6,6,4.6); m.end()

m=S('stalactite_smash','Stalactite Smash',DEEP)
m.hop('hammer',4,8,8,.1); m.add('solid',5,5,4.4,item=True); m.isl(28,18,4)
m.hop('hammer',4,5,8,4.4,0,(-2,2)); m.isl(34,22,4,hills=2)
m.ways(lambda: m.hop('hammer',3,16,14,4.2,0,(-12,),1), lambda: m.hop('hammer',6,6,7,.1,.2,(10,)),dy=0); m.isl(44,22,4,1.2)
m.hop('hammer',3,8,6,4.3); m.add('crumbling',5,5,4.3,item=True); m.isl(30,20,4)
m.hop('hammer',4,8,8,.1,.2); m.end()

m=S('bat_roost','Bat Roost',DEEP)
m.isl(24,16,3); perch(m,2,'crumbling',6,0,True); m.add('crumbling',4,4,4.4,0,2); m.x=0; m.isl(28,18,4)
perch(m,3,'sliding',10,0); m.add('hammer',6,8,4.5); m.isl(34,24,4,hills=2)
d=m.chain((-9,9),2); m.add('crumbling',24,8,d); m.add('hammer',6,8,4.5); m.add('solid',5,5,4.4,item=True); m.isl(30,20,4)
perch(m,2,'crumbling',6,0); perch(m,2,'sliding',8,0,True); perch(m,2,'crumbling',6,0); m.isl(30,20,4); pair(m,'hammer','crumbling',2,6,4); m.end()

m=S('magma_fields','Magma Fields',CRYSTAL)
m.field(6,4,4,3.6,.75); m.isl(30,20,4,item=True)
m.field(7,3,4,4,.8); m.add('hammer',8,8,4); m.add('solid',5,5,4.3,item=True); m.isl(36,26,4,hills=2)
m.hop('fan',2,5,10,4.4); m.hop('crumbling',4,4,4,4.3,0,(-2,2,-1,3),1); m.isl(30,20,4)
m.hop('hammer',3,8,8,.1); m.hop('crumbling',4,4,4,4.3,0,(3,-2,1,-3),2); m.isl(30,20,4)
pair(m,'hammer','crumbling',2,6,4,item=1); m.end()

m=S('howling_tunnels','Howling Tunnels',FUNGUS)
m.hop('fan',2,4,12,4.5); m.add('hammer',6,8,4.4); m.add('solid',5,5,4.4,item=True); m.isl(28,18,4)
for i in range(3): m.add('fan',5,10,4.4); m.add('crumbling',4,4,4.3,0,(-2,2,-2)[i],i==1); m.x=0
m.isl(34,24,4,hills=2); m.add('fan',6,12,4); perch(m,2,'sliding',8,0); m.add('crumbling',5,5,4.3,item=True); m.add('fan',4,10,4.4); m.isl(30,20,4)
m.hop('hammer',3,8,8,.1); m.add('fan',4,12,4.4); m.hop('hammer',1,5,8,4.5); m.isl(32,20,4)
m.hop('sliding',3,12,5,4.4); m.add('crumbling',5,5,4.3,item=True); m.add('fan',5,12,4.4); m.add('hammer',5,8,4.5); m.end()

m=S('bottomless_shaft','Bottomless Shaft',CRYSTAL)
m.isl(22,16,2); m.hop('crumbling',3,6,6,6,-3,(-2,2),1); m.add('hammer',7,9,5.5,-2); m.isl(28,18,5,-2)
d=m.chain((0,),3); m.add('sliding',8,8,d,-2); m.hop('hammer',2,8,8,4.4,-1); m.add('crumbling',5,5,4.3,item=True); m.isl(34,24,5,-3,hills=2)
m.hop('sliding',3,7,7,6,-3); m.add('crumbling',5,5,5.4,-2,item=True); m.add('hammer',6,8,5,-1); m.isl(30,20,5,-3)
m.hop('hammer',3,8,8,.1,-.5); m.add('crumbling',5,5,5,-1.5,item=True); m.isl(30,20,5,-3)
perch(m,2,'crumbling',6,0); m.hop('crumbling',3,6,6,5.2,-2,(-2,2)); m.add('hammer',6,8,5,-1); m.end(5,-2)

m=S('hound_pits','Hound Pits',DEEP)
m.add('dogs',16,26,4); m.hop('hammer',2,7,8,4); m.add('solid',5,5,4.3,item=True); m.isl(30,20,4)
m.ways(lambda: [m.add('dogs',14,30,4.2,0,-12),m.add('hammer',6,8,4.4,0,-12)], lambda: [m.hop('crumbling',4,4,4,4.3,0,(8,11),1),m.add('hammer',6,8,4.4,0,9),m.add('crumbling',4,4,4.4,0,9)]); m.isl(44,22,4)
perch(m,2,'sliding',8,0,True); m.add('dogs',10,24,4.4); m.hop('hammer',2,6,8,4.5); m.isl(34,24,4,hills=2)
pair(m,'hammer','crumbling',2,6,4,item=0); m.add('dogs',12,24,4.3); m.hop('hammer',3,8,8,.1); m.end()

m=S('grinding_gears','Grinding Gears',MINE)
pair(m,'hammer','sliding',1,6,6,item=0); m.isl(28,18,4)
m.hop('hammer',4,8,8,.1); m.add('solid',4,4,4.3,item=True); m.hop('sliding',2,8,7,4.3,.4); m.isl(36,24,4,hills=2)
perch(m,2,'sliding',8,0); m.hop('hammer',1,6,8,4.5); m.add('solid',5,5,4.4,item=True); m.isl(30,20,4)
m.add('fan',5,12,4); pair(m,'hammer','crumbling',2,6,4); perch(m,2,'sliding',8,0,True); m.isl(30,20,4)
m.hop('hammer',3,8,8,.1,.2); m.end()

m=S('heart_of_the_mountain','Heart of the Mountain',('crystals','crystal_pink','mushrooms','lantern','bones'))
m.hop('hammer',4,8,8,.1,.2); m.add('crumbling',4,4,4.2,item=True); m.isl(30,20,4)
perch(m,3,'sliding',10,0); pair(m,'hammer','crumbling',2,6,4,item=0); m.isl(36,24,4,hills=2)
m.hop('fan',2,5,10,4.4); m.hop('hammer',2,6,8,4.5,0,(-2,2)); m.add('solid',5,5,4.3,item=True); m.isl(32,20,4)
perch(m,2,'crumbling',5,0); perch(m,2,'sliding',8,0,True); m.hop('hammer',3,8,8,.1); m.isl(36,24,4,hills=2)
m.add('dogs',12,24,4); m.hop('crumbling',5,4,4,4.3,0,(-3,2,-1,3),2); pair(m,'hammer','sliding',2,6,6,item=1); m.end()

m=S('skyscraper','Skyscraper')
for i,x in enumerate((0,5,0,-5,0,5,0,-5,0)): m.add('crumbling' if i in(3,5,7) else 'solid',6 if i>1 else 10,6 if i>1 else 10,2.8 if i else 1,1.4,x,item=i==4)
m.isl(28,18,3,1.4,0,item=True)
d=m.chain((-7,7),3); m.isl(20,16,d)
for i,x in enumerate((-5,0,0,5,0,0)): m.add('sliding' if i in(2,5) else 'crumbling' if i==3 else 'solid',*((8,8) if i in(2,5) else (6,6)),2.8,1.4,x,item=i==1)
m.isl(28,20,4,1,0); m.add('hammer',8,12,4.2); m.add('hammer',8,10,4.2)
m.add('solid',8,8,7.5,-5,4,True); m.add('solid',8,8,7.5,-5,-4); m.isl(44,30,8.5,-10,0,hills=2); m.hop('crumbling',5,5,5,4.8,-.5,(-3,0,3,0),1); m.end(6,-3)

m=S('leap_of_faith','Leap of Faith')
m.isl(20,18,2,1); m.isl(20,18,8.5,-10); m.hop('solid',3,6,6,4.8,0,(-3,0,3),1)
d=m.chain((0,),3); m.isl(24,24,d,-3)
m.add('solid',8,8,7.5,-6,-5,True); m.isl(24,20,7.5,-6,0); m.field(7,4,5,3.9,.7); m.isl(30,26,8,-9,0,hills=1)
d=m.chain((-8,8),2); m.isl(30,24,d+1,-6,0); m.add('solid',8,8,8,-7,5,True); m.isl(36,28,8,-7,0,hills=2); m.hop('hammer',2,8,10,5.5,-2); m.hop('crumbling',3,5,5,5.6,-1,(3,-3,0),2); m.end(8,-7)

m=S('clockwork','Clockwork')
for i in range(3): m.add('sliding',8,8,4.6,.4 if i else 0,item=i==1); m.add('hammer',8,10,4.6)
m.isl(40,30,4,hills=2)
m.ways(lambda: m.hop('sliding',4,8,8,5,0,(-12,),1), lambda: m.hop('hammer',4,12,12,.1,0,(12,),1)); m.isl(46,30,4,hills=3) # ride the rafts, or run the row of hammers
d=m.chain((-9,9),2); m.isl(30,22,d); m.hop('hammer',2,8,12,4.5); m.hop('crumbling',4,5,5,4.4,0,(-3,0,3,0),1); m.isl(36,24,4.5)
for i in range(2): m.add('sliding',8,8,4.6,item=i==1); m.add('hammer',8,10,4.4)
m.end()

m=S('dog_park','Dog Park')
m.isl(44,30,3,hills=2)
m.ways(lambda: m.add('dogs',36,46,4), lambda: m.hop('crumbling',4,6,6,4.4,0,(24,),1), lambda: m.chain((-22,),4)) # past the lot of them, or round the edge
m.isl(50,32,3,hills=4)
m.add('sliding',12,10,4.5,item=True); m.add('dogs',22,30,4.5,-1); m.isl(40,26,3,hills=2)
m.ways(lambda: m.chain((-10,10),3), lambda: m.hop('hammer',2,8,12,4.5,0,(0,),1)); m.isl(40,26,5); m.hop('crumbling',4,5,5,4.4,0,(-3,0,3,0),1); m.end()

# Made in the map editor and kept as it was drawn, apart from what docs or the commit say. Change it here from now on.
OUT.append("""section grand_finale 1 Grand Tour
rating 0.56
piece hammer 0 0 16 22 26
piece sliding 0 0 38 12 10
piece sliding 0 0.5 52 12 10 item
piece sliding 0 1 66 12 10
piece solid 0 1 89 40 28 item
piece solid -10 2.2 88 10 10
piece solid -10 3.4 88 6 6
piece solid 11 2.2 89 12 8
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
piece sliding 0.5 1.5 253.5 12 12 item
piece sliding 3 1.5 270 12 12
piece crumbling 0.5 1.5 415.5 8 8 item
decor tree_pine -18 1 89.5 -90 3.5
decor rocks -18 1 97 15 2
decor rocks 18 1 81 0 3
decor rocks 18 1 81.5 -90 3
decor rocks -18 1.5 358.5 90 2
decor tree_pine -18 1.5 354.5 45 2
decor rocks 18 1.5 357 75 3
decor tree_pine 18 1.5 345.5 90 2.5
exit 0 1.5 423.5""")

p=os.path.join(os.path.dirname(os.path.abspath(__file__)),'../core/Runtime/Resources/sections.txt'); s=open(p,encoding='utf8').read(); head=s[:s.index('\nsection ')]
open(p,'w',encoding='utf8',newline='\n').write(head+"\n"+"\n\n".join(OUT)+"\n")
