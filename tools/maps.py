"""Writes every section in sections.txt. It's the only place maps are made: change them here and run it, then see "Changing a map" in docs/HANDOVER.md."""
import os
import random
OUT=[]
# How hard each is: how often a decent runner with no upgrades is knocked off in one go at it. `race-tests/rate.sh 6 Decent` measures it, and a match plays
# them from the lowest up. Nobody sees it. (Grand Tour is put a little lower than it measures: the bot is bad at the long walls in it, which people aren't.)
RATING={'bottomless_shaft':7.5, 'hound_pits':9.7, 'crystal_cavern':10, 'clockwork':10.3, 'stalactite_smash':10.5, 'howling_tunnels':10.8, 'mushroom_hollow':11,
    'leap_of_faith':12.2, 'dog_park':12.7, 'bat_roost':16, 'magma_fields':16.2, 'grinding_gears':16.5, 'runaway_carts':21, 'skyscraper':22.2, 'grand_finale':23, 'heart_of_the_mountain':26.5}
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
    def t(s,kind,x=0,y=0,z=0,a=0,b=0,c=0,d=0,p=1,at=0):
        """A trap on the last piece. core/Runtime/Traps.cs says what a to d mean for each kind. p is seconds to go round, at is how many of them it's ahead."""
        s.p.append("trap "+kind+"".join(f" {round(v,3):g}" for v in (x,y,z,a,b,c,d,p,at))); return s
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
        r=RATING.get(s.id,1); d=1 if r<10.4 else 2 if r<16 else 3
        OUT.append("\n".join([f"section {s.id} {d} {s.name}",f"rating {r}"]+(["theme cave"] if s.cave else [])+s.p+s.dec+[f"exit {g(s.x if x is None else x)} {g(s.y+dy)} {g(s.z+gap)}"]))

# What knocks runners off however fast and springy they've become, when they were measured: hammers close together, landing from a wall run on
# something that moves or falls, and small crumbling steps. Long gaps, fans and dogs are only hard for someone with no upgrades, so they're the filling.
# Every hard bit has an island before it, so a fall costs seconds. Boxes go where everyone lands: on steps in the way, just after the jump that earns them.

CRYSTAL,FUNGUS,MINE,DEEP=('crystals','crystals','crystal_pink','stalagmite'),('mushroom','mushrooms','mushrooms','stalagmite'),('lantern','stalagmite','mine_cart','rocks'),('stalagmite','stalagmite','crystal_pink','bones')
def pair(m,a,b,n=2,w=6,t=5,gap=4.6,item=None):
    """Hammer, then something that won't wait for you, n times."""
    for i in range(n): m.add(a,w,8,gap); m.add(b,t,t,gap,item=item==i)
def perch(m,n,kind,t,after,item=False,x=0):
    """Along n walls, and off the end of the last onto one small thing."""
    d=m.chain((x,),n); m.add(kind,t,t,d,0,x,item); m.x=0; return m

# ---------- What's on the traps layer. Each starts with a jump and ends at its last piece. hard is from 0 (fair) to 1 (the brutal bits). ----------

def narrow(hard,wide=8): return wide if hard<.5 else 5   # on the brutal ones, whatever hits you also knocks you off
def spinner(m,hard=0,gap=4,dy=0,way=1,item=False):
    """A round of arms: low ones to jump, and with hard a high one the other way to slide under or time."""
    w=14 if hard<.5 else 10; r=w/2-.4
    m.add('solid',w,w,gap,dy,item=item); m.t('sweeper',y=.4,a=r,b=2+(hard>.5),p=way*(4.4-1.3*hard))
    if hard>.25: m.t('sweeper',y=1.25,a=r,b=1+(hard>.5),p=-way*(5.2-1.7*hard))
def stompers(m,n=4,hard=0,gap=4):
    w=narrow(hard); l=24 if n<=4 else 36; m.add('solid',w,l,gap)
    for i in range(n): m.t('stomper',z=(i+.5)/n*(l-4)-l/2+4,a=w,b=3.5+.6*hard,p=2.9-1.2*hard,at=i*(.95-.3*hard))
def saws(m,n=3,hard=0,gap=4,kind=None):
    w=narrow(hard); m.add('solid',w,20,gap)
    if kind: m.t(*kind[:1],**kind[1])
    for i in range(n): m.t('saw',y=.35,z=(i+.5)/n*18-9,a=(w/2-.8)*(1 if i%2 else -1),c=1.0+.1*hard,p=2.6-.9*hard,at=i*.45)
def spikes(m,hard=0,gap=4):
    w=narrow(hard); m.add('solid',w,20,gap)
    for i in range(5): m.t('spikes',z=i*4-8,a=w,b=3.8,c=.42+.13*hard,p=2.4-.6*hard,at=-i*(.5-.08*hard)+(.8 if i%2 else 0)*(hard>.5))
def flames(m,n=4,hard=0,gap=4):
    w=narrow(hard); m.add('solid',w,20,gap)
    for i in range(n):
        side=1 if i%2 else -1; m.t('flame',x=side*w/2,y=.7,z=(i+.5)/n*18-9,a=-side*w,c=.5+.12*hard,p=2.2-.5*hard,at=i*.7)
def cannons(m,n=4,hard=0,gap=4,w=3):
    """A plank with cannons firing across it from both sides."""
    m.add('solid',w,24,gap)
    for i in range(n):
        side=1 if i%2 else -1; m.t('cannon',x=side*11,y=.8,z=(i+.5)/n*22-11,a=-side*24,c=11+2*hard,d=.7+.15*hard,p=2-.9*hard,at=i*.53)
def boulders(m,hard=0,gap=4,belt=0):
    """They roll down in lanes, and with hard there are too many to stay in one. They burst before the near end, so there's somewhere to land."""
    m.add('solid',10,36,gap)
    if belt: m.t('belt',b=belt)
    for i,x in enumerate((-3.2,0,3.2)): m.t('boulder',x=x,y=1.3,z=18,b=-32,c=8+2*hard,d=1.35+.15*hard,p=3.3-1.5*hard,at=i*(1.15-.5*hard))
def rams(m,n=4,hard=0,gap=4):
    w=6 if hard<.5 else 4; m.add('solid',w,24,gap)
    for i in range(n+(hard>.5)):
        k=n+(hard>.5); side=1 if i%2 else -1; m.t('ram',x=side*w/2,z=(i+.5)/k*22-11,a=-side*(w+.2),b=3.2,p=2.6-1.1*hard,at=i*.62)
def lasers(m,hard=0,gap=4,l=24):
    """Beams that sweep up and down the floor: low ones to jump, high ones to slide under."""
    w=narrow(hard); m.add('solid',w,l,gap)
    for i,(y,z) in enumerate(((.4,-l/4),(1.25,0),(.4,l/4)) if hard<.5 else ((.4,-l*.34),(1.25,-l*.17),(.4,0),(1.25,l*.17),(.4,l*.34))): m.t('laser',y=y,z=z,a=w,b=l*(.16-.02*hard),p=4.2-1.7*hard,at=i*1.1)
def lifts(m,n=3,t=6,rise=3,gap=3.6,item=None):
    """Each is caught low and left high, so they climb."""
    for i in range(n): m.add('solid',t,t,gap,rise*.5+.6 if i==0 else rise*.5+.9,item=item==i); m.t('lift',a=rise,p=3.6,at=i*1.3)
def wheel(m,n=3,r=3.2,t=5,p=7,gap=3.6,dy=0):
    m.add('solid',t,t,gap,dy); m.t('wheel',a=r,b=0,p=p)
    for i in range(1,n): m.add('solid',t,t,-t); m.t('wheel',a=r,b=i/n,p=p)
def blinks(m,n=5,t=5,hard=0,gap=3.8,xs=(0,),dy=0,item=None):
    x=m.x
    for i in range(n): m.add('solid',t,t,gap,dy,x+xs[i%len(xs)],item==i); m.t('blink',c=.62-.1*hard,p=2.9-.5*hard,at=-i*(.72-.1*hard))
    m.x=x
def glass(m,rows=5,cols=3,t=4.5,gap=3):
    """One pane in each row holds. The first one over finds out which, and everyone after can see what's left."""
    for r in range(rows):
        for c in range(cols): m.add('solid',t,t,gap,0,(c-(cols-1)/2)*(t+1),stay=True); m.t('glass',a=r,b=c,c=cols)
        m.z+=gap+t
    m.x=0
def belts(m,n=2,speed=4.5,gap=4,item=False):
    """Carried to one side, then the other, past spikes."""
    for i in range(n):
        m.add('solid',8,20,gap if i==0 else .1,item=item and i==0); m.t('belt',a=speed*(1 if i%2 else -1)); m.t('spikes',z=-3,a=8,b=3,c=.4,p=2.3,at=i); m.t('spikes',z=5,a=8,b=3,c=.4,p=2.3,at=i+1.1)
def bounces(m,n=4,t=5,up=14,gap=4.5,xs=(0,),dy=0,item=None):
    x=m.x
    for i in range(n): m.add('solid',t,t,gap if i else min(gap,4.2),dy if i else min(dy,.5),x+xs[i%len(xs)],item==i); m.t('bounce',a=up)
    m.x=x
def geysers(m,n=5,t=4,hard=0,gap=4.2,xs=(0,),item=None):
    """Lava bursts out of every gap just as anyone would like to cross it."""
    x=m.x
    for i in range(n): m.add('solid',t,t,gap,0,x+xs[i%len(xs)],item==i); m.t('geyser',y=-6,z=-t/2-gap/2,a=1.5,b=11,c=.42+.1*hard,p=2.5-.4*hard,at=i*.9)
    m.x=x
def ice(m,hard=0,gap=4,l=20):
    w=narrow(hard); m.add('solid',w,l,gap); m.t('ice')
    for i in range(2+(hard>.5)): m.t('saw',y=.35,z=(i-.5-(hard>.5)/2)*l*.32,a=(w/2-.8)*(1 if i%2 else -1),c=1,p=2.9-.9*hard,at=i*.8)
def rink(m,hard=0,gap=4):
    """Arms over ice."""
    w=14 if hard<.5 else 10; m.add('solid',w,w,gap); m.t('ice'); m.t('sweeper',y=.4,a=w/2-.4,b=2+(hard>.8),p=4.2-hard)

m=S('crystal_cavern','Crystal Cavern',CRYSTAL)
m.isl(28,18,3,item=True); m.hop('crumbling',4,4,4,4.3,0,(-3,2,-1,3),2); lasers(m); m.isl(30,20,4)
m.hop('hammer',3,8,8,.1); m.add('crumbling',5,5,4.4,item=True); blinks(m,4,5); m.isl(36,26,4,hills=2,item=True)
# Brutal: panes you have to guess, then beams that come at you, then spinning arms.
glass(m,5,3); lasers(m,1,3.6); spinner(m,.6,4); m.isl(32,22,4)
perch(m,2,'sliding',8,0); spinner(m,0,4.5,item=True); pair(m,'hammer','crumbling',2,6,4,item=0); m.end()

m=S('mushroom_hollow','Mushroom Hollow',FUNGUS)
bounces(m,4,5,14,4.5,(-3,0,3,0),.3,1); m.isl(28,18,4,1)
m.hop('hammer',2,6,9,3.5,1); m.add('crumbling',4,4,4,.6,item=True); geysers(m,3,5); m.isl(34,24,4,0,hills=2,item=True)
# Brutal: small caps with lava bursting between them, which never let you stop.
bounces(m,3,4,14,5,(-2,2)); geysers(m,5,4,1,4.2,(0,-2,2)); bounces(m,3,4,14.5,5.3,(2,-2),.4); spinner(m,1,5); flames(m,5,.8); m.isl(30,20,4.2)
perch(m,2,'crumbling',6,0,True); saws(m,3,.3); m.hop('solid',2,4,4,4.3,0,(-3,2)); m.end()

m=S('runaway_carts','Runaway Carts',MINE)
m.add('crumbling',4,12,3); m.add('sliding',6,6,4.5,item=True); belts(m,2); m.isl(28,18,4)
m.hop('sliding',2,12,5,4.4); boulders(m); m.add('crumbling',5,5,4.3,item=True); m.isl(34,24,4,hills=2)
m.ways(lambda: pair(m,'hammer','sliding',3,6,6,item=1), lambda: m.chain((15,),4)); m.isl(44,22,4,item=True)
# Brutal: boulders, twice, and in between a belt that carries you back into the saws.
boulders(m,.6); saws(m,4,.8,4,('belt',dict(b=-2.5))); boulders(m,.8); m.isl(30,20,4)
m.hop('hammer',2,8,6,4.4); m.add('crumbling',5,5,4.3,item=True); rams(m,3); m.end()

m=S('stalactite_smash','Stalactite Smash',DEEP)
m.hop('hammer',3,8,8,.1); m.add('solid',5,5,4.4,item=True); stompers(m,4); m.isl(28,18,4)
m.hop('hammer',2,5,8,4.4,0,(-2,2)); spikes(m,.2); wheel(m); saws(m,3,.1); m.isl(34,22,4,hills=2,item=True)
# Brutal: no room to stand between the stompers.
stompers(m,7,.8); m.hop('hammer',2,6,7,.1); stompers(m,6,.95); m.isl(44,22,4)
m.ways(lambda: m.hop('hammer',3,16,14,4.2,0,(-12,),1), lambda: m.hop('hammer',6,6,7,.1,.2,(10,)),dy=0); m.isl(30,20,4,1.2)
rams(m,4,.3); m.add('crumbling',5,5,4.3,item=True); m.hop('hammer',2,8,8,.1,.2); m.end()

m=S('bat_roost','Bat Roost',DEEP)
m.isl(24,16,3); perch(m,2,'crumbling',6,0,True); blinks(m,3,5,0,3.8,(-2,2)); m.isl(28,18,4)
perch(m,3,'sliding',10,0); wheel(m); m.isl(34,24,4,hills=2,item=True)
# Brutal: nothing here is there for long.
blinks(m,3,6,.3,4,(-1.5,1.5)); m.chain((0,),2); m.z+=30; m.add('solid',8,8,0); m.t('blink',c=.65,p=2.8); wheel(m,2,3.2,5,6.5,3.8); blinks(m,3,4,.8,4,(2,-2)); m.isl(30,20,4)
perch(m,2,'sliding',8,0,True); m.add('crumbling',5,5,4.4); flames(m,4,.2); spinner(m,.1); pair(m,'hammer','crumbling',1,6,4); m.end()

m=S('magma_fields','Magma Fields',CRYSTAL)
m.field(5,4,4,3.6,.75); geysers(m,4,5,0,4.2,(0,),1); m.isl(30,20,4)
m.field(5,3,4,4,.8); m.add('hammer',8,8,4); belts(m,2); m.isl(36,26,4,hills=2,item=True)
# Brutal: fire from below and from both sides.
geysers(m,4,4,.8,4.2,(-2,2,0)); flames(m,5,.8); m.hop('crumbling',2,4,4,4.3,0,(2,-2)); geysers(m,3,4,.9,4.2,(2,-2)); flames(m,5,.9); m.isl(30,20,4)
bounces(m,3,5,14,4.5,(-2,2)); lasers(m,.2); m.hop('crumbling',4,4,4,4.3,0,(3,-2,1,-3),2); m.end()

m=S('howling_tunnels','Howling Tunnels',FUNGUS)
m.hop('fan',2,4,12,4.5); m.add('hammer',6,8,4.4); m.add('solid',5,5,4.4,item=True); cannons(m,3,0,4,5); m.isl(28,18,4)
for i in range(2): m.add('fan',5,10,4.4); m.add('crumbling',4,4,4.3,0,(-2,2,-2)[i],i==1); m.x=0
spinner(m,.3); m.isl(34,24,4,hills=2,item=True)
# Brutal: planks through crossfire, with the wind pushing.
cannons(m,5,.8); m.add('fan',4,10,4.4); cannons(m,6,1); m.add('fan',4,10,4.4); rams(m,4,.7); m.isl(30,20,4)
m.hop('sliding',2,12,5,4.4); m.add('crumbling',5,5,4.3,item=True); m.add('fan',5,12,4.4); blinks(m,3,5); m.add('hammer',5,8,4.5); m.end()

m=S('bottomless_shaft','Bottomless Shaft',CRYSTAL)
m.isl(22,16,2); m.hop('crumbling',3,6,6,6,-3,(-2,2),1); m.add('hammer',7,9,5.5,-2); m.isl(28,18,5,-2)
d=m.chain((0,),3); m.add('sliding',8,8,d,-2); saws(m,3,.3,4.4); m.add('crumbling',5,5,4.3,item=True); m.isl(34,24,5,-3,hills=2,item=True)
# Brutal: back up the shaft, on things that won't stay still.
lifts(m,2,5,3); wheel(m,3,3.2,4,6,4,.5); lifts(m,2,5,3.4); blinks(m,3,4,.8,4,(-2,2)); wheel(m,2,3.2,4,-5.5,4); lasers(m,1); m.isl(30,20,4)
m.hop('hammer',2,8,8,.1,-.5); m.add('crumbling',5,5,5,-1.5,item=True); m.hop('sliding',2,7,7,6,-3); stompers(m,4,.3); m.isl(30,20,5,-3)
m.hop('crumbling',3,6,6,5.2,-2,(-2,2)); m.end(5,-2)

m=S('hound_pits','Hound Pits',DEEP)
m.add('dogs',16,26,4); spikes(m); m.add('solid',5,5,4.3,item=True); m.isl(30,20,4)
m.ways(lambda: [m.add('dogs',14,30,4.2,0,-12),m.add('hammer',6,8,4.4,0,-12)], lambda: [m.hop('crumbling',4,4,4,4.3,0,(8,11),1),m.add('hammer',6,8,4.4,0,9),m.add('crumbling',4,4,4.4,0,9)]); m.isl(44,22,4,item=True)
# Brutal: a frozen run with saws and arms on it, and nothing to hold on to.
ice(m,.7); rink(m,.6); spikes(m,1); rink(m,1); m.isl(34,24,4,hills=2)
pair(m,'hammer','crumbling',1,6,4,item=0); m.add('dogs',12,24,4.3); rams(m,3,.2); m.end()

m=S('grinding_gears','Grinding Gears',MINE)
pair(m,'hammer','sliding',1,6,6,item=0); saws(m); m.isl(28,18,4)
spinner(m,.3); m.add('solid',4,4,4.3,item=True); m.hop('sliding',2,8,7,4.3,.4); stompers(m,4,.4); m.isl(36,24,4,hills=2,item=True)
# Brutal: inside the machine.
saws(m,4,.8,4,('belt',dict(b=-2))); spinner(m,.8); rams(m,4,.7); belts(m,2,5.5); wheel(m,3,3.2,4,5.5,4); stompers(m,6,.7); spinner(m,.9,4,0,-1); m.isl(30,20,4)
perch(m,2,'sliding',8,0,True); m.add('fan',5,12,4); m.hop('hammer',3,8,8,.1,.2); m.end()

m=S('heart_of_the_mountain','Heart of the Mountain',('crystals','crystal_pink','mushrooms','lantern','bones'))
m.hop('hammer',3,8,8,.1,.2); m.add('crumbling',4,4,4.2,item=True); geysers(m,3,4,.4); m.isl(30,20,4)
perch(m,3,'sliding',10,0); lasers(m,.6); m.add('crumbling',5,5,4.3,item=True); m.isl(36,24,4,hills=2,item=True)
# Brutal, and then again: one of everything.
glass(m,2,3); stompers(m,6,.6,3.6); blinks(m,3,4,.6,4,(-2,2)); spinner(m,.8); m.isl(30,20,4,item=True)
geysers(m,3,4,.8,4.2,(2,-2)); ice(m,.8); cannons(m,5,.8); bounces(m,3,4,14,5,(-2,2)); flames(m,5,.8); m.isl(36,24,4.5,hills=2)
m.hop('crumbling',4,4,4,4.3,0,(-3,2,-1,3),2); pair(m,'hammer','sliding',2,6,6,item=1); m.end()

m=S('skyscraper','Skyscraper')
for i,x in enumerate((0,5,0,-5,0)): m.add('crumbling' if i==3 else 'solid',6 if i>1 else 10,6 if i>1 else 10,2.8 if i else 1,1.4,x,item=i==4)
m.x=0; lifts(m,2,6,3); m.isl(28,18,3,1.4,0,item=True)
d=m.chain((-7,7),3); m.isl(20,16,d); rams(m,3); m.isl(28,20,4,item=True)
# Brutal: the building site. Up the hoists, and past the rams between them.
lifts(m,2,5,3.4); rams(m,4,1); lifts(m,2,5,3.4); cannons(m,5,.8); wheel(m,3,3.2,4,5.5,4); stompers(m,7,1); m.isl(28,20,4)
m.add('hammer',8,12,4.2); m.add('solid',8,8,7.5,-5,4,True); m.x=0; m.isl(44,30,8.5,-8,0,hills=2); m.hop('crumbling',5,5,5,4.8,-.5,(-3,0,3,0),1); m.end(6,-3)

m=S('leap_of_faith','Leap of Faith')
m.isl(20,18,2,1); m.isl(20,18,8.5,-10); bounces(m,3,6,14,4.8,(-3,0,3),0,1)
m.isl(24,20,5); d=m.chain((0,),3); m.isl(24,24,d,-3); lifts(m,2,6,3); wheel(m); m.isl(24,20,4)
m.add('solid',8,8,7.5,-6,-5,True); m.isl(24,20,7.5,-6,0,item=True)
# Brutal: panes, caps and platforms that come and go, with long drops between.
glass(m,3,3); bounces(m,3,5,14.5,5,(-2,2)); blinks(m,3,5,.6,4.1,(2,-2),-.5); bounces(m,2,5,14.5,5,(2,-2)); m.isl(30,26,6,-3,0,hills=1)
m.field(5,4,5,3.9,.7); d=m.chain((-8,8),2); m.isl(30,24,d+1,-6,0); m.add('solid',8,8,8,-7,5,True); m.x=0; m.isl(36,28,8,-7,0,hills=2); m.hop('hammer',2,8,10,5.5,-2); m.end(8,-7)

m=S('clockwork','Clockwork')
for i in range(2): m.add('sliding',8,8,4.6,.4 if i else 0,item=i==1); m.add('hammer',8,10,4.6)
spinner(m); m.isl(40,30,4,hills=2)
m.ways(lambda: m.hop('sliding',4,8,8,5,0,(-12,),1), lambda: m.hop('hammer',4,12,12,.1,0,(12,),1)); m.isl(46,30,4,hills=3,item=True) # ride the rafts, or run the row of hammers
saws(m,3,.2); rams(m,4,.2); m.isl(30,20,4,item=True)
# Brutal: three clocks, each quicker than the last.
spinner(m,.5); wheel(m,3,3.2,4,6.5,4); spinner(m,.8,4,0,-1); stompers(m,4,.8); spinner(m,1); m.isl(36,24,4.5)
d=m.chain((-9,9),2); m.isl(30,22,d); m.hop('crumbling',4,5,5,4.4,0,(-3,0,3,0),1); m.add('hammer',8,10,4.4); m.end()

m=S('dog_park','Dog Park')
m.isl(44,30,3,hills=2)
m.ways(lambda: m.add('dogs',36,46,4), lambda: m.hop('crumbling',4,6,6,4.4,0,(24,),1), lambda: m.chain((-22,),4)) # past the lot of them, or round the edge
m.isl(50,32,3,hills=2)
m.add('sliding',12,10,4.5,item=True); bounces(m,3,6,14,4.5,(-3,3)); m.add('dogs',22,30,4.5,-1); m.isl(40,26,3,hills=2,item=True)
# Brutal: the agility course.
rams(m,4,.7); lasers(m,.9); spikes(m,.9); cannons(m,4,.6); spinner(m,.8); m.isl(40,26,5)
m.hop('crumbling',4,5,5,4.4,0,(-3,0,3,0),1); m.end()

m=S('grand_finale','Grand Tour')
# The first part was drawn by hand.
m.p+="""piece hammer 0 0 16 22 26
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
decor tree_pine 18 1.5 345.5 90 2.5""".split('\n'); m.dec=[l for l in m.p if l.startswith('decor')]; m.p=[l for l in m.p if not l.startswith('decor')]
m.y,m.z=1.5,419.5
m.isl(36,24,4,hills=2,item=True)
# Brutal: a souvenir from everywhere.
bounces(m,3,4,14,5,(-2,2)); boulders(m,.7,5); glass(m,3,3); saws(m,4,.8,3.6); blinks(m,3,4,.8,4,(2,-2)); stompers(m,4,.9); m.end()

p=os.path.join(os.path.dirname(os.path.abspath(__file__)),'../core/Runtime/Resources/sections.txt'); s=open(p,encoding='utf8').read(); head=s[:s.index('\nsection ')]
open(p,'w',encoding='utf8',newline='\n').write(head+"\n"+"\n\n".join(OUT)+"\n")
