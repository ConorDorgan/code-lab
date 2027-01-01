"""Writes every section in sections.txt. It's the only place maps are made: change them here and run it, then see "Changing a map" in docs/HANDOVER.md."""
import os
import random
OUT=[]
# How hard each is: how often a decent runner with no upgrades is knocked off in one go at it, and twice how often one who's practised is, who matters more.
# `race-tests/rate.sh 4 Decent` and `rate.sh 4 Good` measure it, and a match plays them from the lowest up. Nobody sees it. (Decent runners hadn't finished the last one.)
# The owner wants a practised player to get through the first ones alone at the first go, with a fall or two, and the last to be very hard for them too.
RATING={'mushroom_hollow':4, 'dog_park':6.5, 'clockwork':6.6, 'howling_tunnels':7, 'crystal_cavern':7.3,
    'leap_of_faith':15, 'hound_pits':17.3, 'magma_fields':19.8, 'runaway_carts':20.8, 'stalactite_smash':21, 'bottomless_shaft':21.8,
    'grinding_gears':25.3, 'bat_roost':29, 'skyscraper':42.3, 'grand_finale':56.3, 'heart_of_the_mountain':90}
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
            for i in range(n): s.wall(s.x+x+(2 if (i+k)%2==0 else -2),1+12*i,16,7+2*i,10+2*i)
        return 12*n+6
    def field(s,rows,cols,t,gap,drop=0):
        """A floor of crumbling tiles with holes. The first and last rows and one winding path are always whole."""
        keep=cols//2
        for r in range(rows):
            keep=max(0,min(cols-1,keep+s.r.choice((-1,0,1))))
            for c in range(cols):
                if r and abs(c-keep)>1 and s.r.random()<drop: continue
                s.add('crumbling',t,t,gap if r else 3.5,0,s.x+(c-(cols-1)/2)*(t+min(gap,2)),stay=True)
            s.z+=(gap if r else 3.5)+t
        return s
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
        r=RATING.get(s.id,1); d=1 if r<10 else 2 if r<24 else 3
        OUT.append("\n".join([f"section {s.id} {d} {s.name}",f"rating {r}"]+(["theme cave"] if s.cave else [])+s.p+s.dec+[f"exit {g(s.x if x is None else x)} {g(s.y+dy)} {g(s.z+gap)}"]))

# The courses go from a gentle first one to a final that's hard all the way, in even steps: that's what the owner asked for. Each is about something of its own.
# What knocks runners off however fast and springy they've become, when they were measured: hammers close together, landing from a wall run on
# something that moves or falls, and small crumbling steps. Long gaps, fans and dogs are only hard for someone with no upgrades.
# An easy course has an island after every obstacle or two. A hard one has longer between them, so a fall costs more. Boxes go where everyone lands.

CRYSTAL,FUNGUS,MINE,DEEP=('crystals','crystals','crystal_pink','stalagmite'),('mushroom','mushrooms','mushrooms','stalagmite'),('lantern','stalagmite','mine_cart','rocks'),('stalagmite','stalagmite','crystal_pink','bones')
def pair(m,a,b,n=2,w=6,t=5,gap=4.6,item=None):
    """Hammer, then something that won't wait for you, n times."""
    for i in range(n): m.add(a,w,8,gap); m.add(b,t,t,gap,item=item==i)
def perch(m,n,kind,t,item=False):
    """Along n walls, and off the end of the last onto one small thing."""
    d=m.chain((0,),n); m.add(kind,t,t,d,item=item)

# ---------- What's on the traps layer. Each starts with a jump and ends at its last piece. hard is from 0 (fair) to 1 (brutal). ----------

def narrow(hard,wide=8): return wide if hard<.5 else 5   # on the brutal ones, whatever hits you also knocks you off
def spinner(m,hard=0,gap=4,dy=0,way=1,item=False):
    """A round of arms: low ones to jump, and with hard a high one the other way to slide under or time."""
    w=14 if hard<.5 else 10; r=w/2-.4
    m.add('solid',w,w,gap,dy,item=item); m.t('sweeper',y=.4,a=r,b=2+(hard>.5),p=way*(4.4-1.3*hard))
    if hard>.25: m.t('sweeper',y=1.25,a=r,b=1+(hard>.5),p=-way*(5.2-1.7*hard))
def pinwheels(m,n=3,hard=0,gap=4,kind=None):
    """Small arms all along one plank, each turning against the last."""
    w=8 if hard<.5 else 6; m.add('solid',w,n*9+1,gap)
    if kind: m.t(kind)
    for i in range(n): m.t('sweeper',y=.4,z=(i-(n-1)/2)*9,a=w/2-.3,b=2+(hard>.8),p=(1 if i%2 else -1)*(3.8-1.1*hard),at=i*.6)
def merry(m,n=2,hard=0,gap=3.8,item=None):
    """Arms that go round on a platform that goes up and down."""
    for i in range(n): m.add('solid',8,8,gap,2 if i==0 else 2.4,item=item==i); m.t('lift',a=3,p=4.2,at=i*1.4); m.t('sweeper',y=.4,a=3.6,b=2,p=(1 if i%2 else -1)*(4.2-1.2*hard))
def stompers(m,n=4,hard=0,gap=4):
    w=narrow(hard); l=24 if n<=4 else 36; m.add('solid',w,l,gap)
    for i in range(n): m.t('stomper',z=(i+.5)/n*(l-4)-l/2+4,a=w,b=3.5+.6*hard,p=2.9-1.2*hard,at=i*(.95-.3*hard))
def wave(m,hard=0,gap=4):
    """Stompers that come down one after another at a run: keep up with them, or wait for the next lot."""
    w=narrow(hard); m.add('solid',w,36,gap)
    for i in range(8): m.t('stomper',z=i*4-13,a=w,b=3.6,p=3.2-.8*hard,at=-i*.5)
def saws(m,n=3,hard=0,gap=4,kind=None):
    w=narrow(hard); m.add('solid',w,20,gap)
    if kind: m.t('belt',b=kind)
    for i in range(n): m.t('saw',y=.35,z=(i+.5)/n*18-9,a=(w/2-.8)*(1 if i%2 else -1),c=1.0+.1*hard,p=2.6-.9*hard,at=i*.45)
def spikes(m,hard=0,gap=4):
    w=narrow(hard); m.add('solid',w,20,gap)
    for i in range(5): m.t('spikes',z=i*4-8,a=w,b=3.8,c=.42+.13*hard,p=2.4-.6*hard,at=-i*(.5-.08*hard)+(.8 if i%2 else 0)*(hard>.5))
def flames(m,n=4,hard=0,gap=4):
    w=narrow(hard); m.add('solid',w,20,gap)
    for i in range(n):
        side=1 if i%2 else -1; m.t('flame',x=side*w/2,y=.7,z=(i+.5)/n*18-9,a=-side*w,c=.5+.12*hard,p=2.2-.5*hard,at=i*.7)
def gates(m,n=3,hard=0,gap=4):
    """Fire from both sides at once, meeting in the middle: each opens for a moment, and there's just room to wait between them."""
    w=narrow(hard); m.add('solid',w,n*8,gap)
    for i in range(n):
        for side in (-1,1): m.t('flame',x=side*w/2,y=.7,z=(i-(n-1)/2)*8,a=-side*w/2,c=.55+.1*hard,p=2.4-.4*hard,at=i*.9)
def cannons(m,n=4,hard=0,gap=4,w=3):
    """A plank with cannons firing across it from both sides."""
    m.add('solid',w,24,gap)
    for i in range(n):
        side=1 if i%2 else -1; m.t('cannon',x=side*11,y=.8,z=(i+.5)/n*22-11,a=-side*24,c=11+2*hard,d=.7+.15*hard,p=2-.9*hard,at=i*.53)
def broadside(m,n=4,t=5,hard=0,gap=4.2,xs=(0,),item=None):
    """Stepping stones, each with a cannon trained on it."""
    x=m.x
    for i in range(n):
        side=1 if i%2 else -1; m.add('solid',t,t,gap,0,x+xs[i%len(xs)],item==i); m.t('cannon',x=side*11,y=.8,a=-side*24,c=11+2*hard,d=.7+.15*hard,p=2.3-.9*hard,at=i*.7)
    m.x=x
def boulders(m,hard=0,gap=4,belt=0):
    """They roll down in lanes, and with hard there are too many to stay in one. They burst before the near end, so there's somewhere to land."""
    m.add('solid',10,36,gap)
    if belt: m.t('belt',b=belt)
    for i,x in enumerate((-3.2,0,3.2)): m.t('boulder',x=x,y=1.3,z=18,b=-32,c=8+2*hard,d=1.35+.15*hard,p=3.3-1.5*hard,at=i*(1.15-.5*hard))
def rams(m,n=4,hard=0,gap=4):
    w=6 if hard<.5 else 4; m.add('solid',w,24,gap)
    for i in range(n+(hard>.5)):
        k=n+(hard>.5); side=1 if i%2 else -1; m.t('ram',x=side*w/2,z=(i+.5)/k*22-11,a=-side*(w+.2),b=3.2,p=2.6-1.1*hard,at=i*.62)
def lasers(m,hard=0,gap=4,l=24,ice=False):
    """Beams that sweep up and down the floor: low ones to jump, high ones to slide under."""
    w=narrow(hard); m.add('solid',w,l,gap)
    if ice: m.t('ice')
    for i,(y,z) in enumerate(((.4,-l/4),(1.25,0),(.4,l/4)) if hard<.5 else ((.4,-l*.34),(1.25,-l*.17),(.4,0),(1.25,l*.17),(.4,l*.34))): m.t('laser',y=y,z=z,a=w,b=l*(.16-.02*hard),p=4.2-1.7*hard,at=i*1.1)
def treadmill(m,hard=0,gap=4):
    """A belt that runs backwards, with beams to get over and under on the way."""
    w=narrow(hard); m.add('solid',w,20,gap); m.t('belt',b=-2-1.2*hard)
    for i,(y,z) in enumerate(((.4,-4),(1.25,1),(.4,6))): m.t('laser',y=y,z=z,a=w,b=2,p=3.8-1.2*hard,at=i*1.1)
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
        for c in range(cols): m.add('solid',t,t,gap,0,m.x+(c-(cols-1)/2)*(t+1),stay=True); m.t('glass',a=r,b=c,c=cols)
        m.z+=gap+t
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
def planks(m,n=4,w=3,l=10,gap=3.5,side=4,dy=0):
    """Narrow ones, first to one side and then the other."""
    m.hop('solid',n,w,l,gap,dy,(-side/2,side/2))

# ==================== 1 to 5: getting to know everything. An island after each obstacle, and wide floors. ====================

m=S('dog_park','Dog Park')
# A walk in the park: one of each simple thing, with the dogs as the only hurry.
m.hop('solid',3,8,8,2.6,.2,(-3,3,0)); m.isl(36,24,3,hills=2,item=True)
spinner(m); m.isl(30,20,3.5)
m.ways(lambda: m.add('dogs',26,34,3.5), lambda: m.hop('solid',5,6,6,2.8,0,(18,21))); m.isl(50,30,3,hills=3,item=True) # past them, or round the edge
bounces(m,3,6,13,4,(-2,2),.3); m.isl(36,24,3.5,hills=1)
spikes(m); m.add('sliding',12,10,3.6,item=True); m.isl(40,26,3.5,hills=2)
m.hop('hammer',2,12,12,3); belts(m,1,2.5); m.isl(36,22,3.5,hills=1); m.hop('solid',3,7,7,3,.3,(3,-3,0),1); m.end(3)

m=S('mushroom_hollow','Mushroom Hollow',FUNGUS)
# Toadstools: across, up like stairs, and back down.
bounces(m,4,5,14,4.4,(-3,0,3,0),.4,1); m.isl(32,20,4,1,item=True)
bounces(m,4,5,16,4,(2,-2),2); m.isl(36,24,3.5,.5,hills=2)
m.hop('crumbling',4,4,4,4.1,-.8,(-3,1,3,0),1); spinner(m,0,4); m.isl(28,18,4,-1)
geysers(m,4,5,.3,4); m.isl(34,22,3.8,hills=2,item=True)
m.ways(lambda: (setattr(m,'x',m.x-9),bounces(m,4,5,14,4.4,(-1,1),.2,1)), lambda: (setattr(m,'x',m.x+9),m.hop('hammer',3,8,10,2.5)),dy=.8); m.isl(40,24,3.5,0,hills=2)
saws(m,3,.3); m.isl(28,18,4,item=True); bounces(m,3,4.5,15,4.5,(2,-2),1); m.hop('sliding',1,8,8,4,-1); m.end(3.8,-.5)

m=S('crystal_cavern','Crystal Cavern',CRYSTAL)
# Beams between the crystals: one thing to jump or slide at a time.
m.hop('solid',3,6,8,3.2,.4,(-3,3,0),2); m.isl(30,20,3.5)
lasers(m); m.isl(32,20,4,hills=1,item=True)
blinks(m,4,6,0,3.4); m.isl(34,22,3.8,hills=2)
glass(m,2,2); m.isl(30,20,3.5,item=True)
m.hop('hammer',2,8,10,3.5); lasers(m,.2,3.8); m.isl(36,24,4,hills=2)
m.hop('crumbling',5,5,5,4,0,(-3,-1,2,3),2); spinner(m,0,4); m.isl(28,18,4,item=True)
perch(m,2,'solid',10); m.hop('sliding',2,8,8,4); m.end(3.8)

m=S('clockwork','Clockwork')
# Everything turns. Learn to go with it.
for i in range(2): m.add('sliding',8,8,4.2,.3 if i else 0,item=i==1); m.add('hammer',9,10,4.2)
m.isl(30,20,4); spinner(m); m.add('crumbling',6,6,4,item=True); spinner(m,.1,4,0,-1); m.isl(40,26,4,hills=2)
wheel(m,3,3,6,8,3.4); m.isl(30,20,4,item=True)
m.ways(lambda: m.hop('sliding',4,8,8,4.6,0,(-12,),1), lambda: m.hop('hammer',4,12,12,.1,0,(12,),1)); m.isl(46,26,4,hills=3) # ride the rafts, or run the row of hammers
pinwheels(m,3); m.isl(30,20,4,item=True)
merry(m,2); m.isl(34,22,3.8,1.6,hills=1); stompers(m,4,.1); m.hop('hammer',2,8,10,4); m.end(4)

m=S('howling_tunnels','Howling Tunnels',FUNGUS)
# The wind shoves you right, and there's always something waiting there.
m.hop('fan',2,6,12,4); m.add('solid',6,6,4,item=True); m.isl(28,18,4)
cannons(m,3,0,4,5); m.add('fan',6,14,4); m.isl(34,22,4,hills=2,item=True)
m.hop('fan',3,5,10,4.2,.5,(-2,1)); m.add('crumbling',5,5,4.2); m.isl(30,20,4,.5)
broadside(m,4,6,0,3.8,(-2,2),2); m.isl(32,22,4,hills=2)
m.hop('fan',2,5,12,4.2); rams(m,3,.1); m.add('crumbling',5,5,4.2,item=True); m.isl(36,24,4,hills=2)
m.add('fan',5,14,4.2); spinner(m,.2); m.add('fan',5,12,4.2); blinks(m,3,5,.1,3.8,item=1); cannons(m,4,.2,4,4); m.end(4)

# ==================== 6 to 10: two or three things between islands, and less floor. ====================

m=S('leap_of_faith','Leap of Faith')
# Down and down: big drops onto things that may not hold.
m.isl(20,18,2,1); m.isl(20,18,8.5,-10,4); bounces(m,3,6,14,4.8,(-3,0,3),0,1); m.add('crumbling',6,6,7,-4)
m.isl(24,20,6,-3,0); glass(m,3,2); m.hop('crumbling',2,5,5,4.4,-1.5,(-2,2)); m.isl(28,22,7,-5,0,hills=1,item=True)
d=m.chain((0,),3); m.isl(24,20,d,-3); lifts(m,2,6,3); wheel(m); m.add('solid',8,8,7.5,-7,-5,True); m.isl(30,24,7.5,-6,0,hills=1)
m.field(5,4,5,3.9,.7); m.add('solid',6,6,7,-5); bounces(m,3,5,14.5,5,(2,-2)); m.isl(30,22,7,-4,0,item=True)
blinks(m,3,5,.4,4,(2,-2),-1); m.add('solid',8,8,8,-7,5,True); m.isl(36,26,8,-7,0,hills=2); planks(m,3,3,9,4,5,-1.5); m.hop('hammer',2,8,10,5,-2); m.end(8,-7)

m=S('hound_pits','Hound Pits',DEEP)
# A frozen den. The dogs are quick, and you can't stop.
m.add('dogs',16,26,4); m.add('crumbling',5,5,4.3,item=True); ice(m,.2); m.isl(30,20,4)
rink(m,.2); m.add('dogs',14,24,4); m.isl(34,22,4,hills=2,item=True)
m.ways(lambda: [m.add('dogs',14,30,4.2,0,-12),m.add('hammer',6,8,4.4,0,-12)], lambda: [m.hop('crumbling',4,4,4,4.3,0,(8,11),1),m.add('hammer',6,8,4.4,0,9),m.add('crumbling',4,4,4.4,0,9)]); m.isl(44,22,4,item=True)
ice(m,.6); rink(m,.6); m.add('crumbling',5,5,4.2); m.isl(34,22,4,hills=2)
lasers(m,.3,4,24,True); m.add('dogs',12,24,4.3); spikes(m,.6); m.isl(30,20,4,item=True)
pinwheels(m,3,.3,4,'ice'); pair(m,'hammer','crumbling',1,6,4,item=0); m.add('dogs',12,24,4.3); m.end()

m=S('bat_roost','Bat Roost',DEEP)
# Nothing here is there for long: walls, and platforms that come and go.
blinks(m,4,5.5,0,3.7,(-1.5,1.5),0,2); m.isl(26,18,4)
perch(m,2,'crumbling',6,True); blinks(m,3,5,.3,3.9,(2,-2)); saws(m,3,.3); m.isl(32,22,4,hills=2,item=True)
perch(m,3,'sliding',9); wheel(m,3,3.2,5,6.5); m.isl(28,18,4); blinks(m,4,5,.4,3.9,(-1.5,1.5)); rams(m,3,.3); m.isl(30,20,4,item=True)
blinks(m,3,6,.3,4); d=m.chain((0,),2); m.add('solid',8,8,d); m.t('blink',c=.65,p=2.8); flames(m,4,.4); m.isl(34,22,4,hills=2)
planks(m,3,3,9,3.6,3); blinks(m,4,5,.4,3.9,(1.5,-1.5),.3,2); spinner(m,.2); m.add('crumbling',5,5,4.3); m.end()

m=S('runaway_carts','Runaway Carts',MINE)
# Against the traffic.
m.add('crumbling',5,12,3); m.hop('sliding',2,8,7,4.2,0,(0,),1); boulders(m); m.isl(28,18,4)
belts(m,2); rams(m,3,.3); m.add('crumbling',5,5,4.3,item=True); m.isl(34,24,4,hills=2)
m.ways(lambda: pair(m,'hammer','sliding',3,6,6,item=1), lambda: m.chain((15,),4)); m.isl(44,22,4,item=True)
boulders(m,.4,4,-1.2); saws(m,3,.5,4,-2); m.add('crumbling',5,5,4.2); m.isl(30,20,4,item=True)
treadmill(m,.45); rams(m,4,.45); m.isl(28,18,4); boulders(m,.6); m.isl(32,20,4,hills=1)
m.hop('hammer',2,8,6,4.4); m.add('crumbling',5,5,4.3,item=True); belts(m,2,5); m.hop('sliding',2,7,6,4.4); m.end()

m=S('magma_fields','Magma Fields',CRYSTAL)
# Fire from below and from both sides.
m.field(4,4,4.5,3.5,.6); geysers(m,4,5,.2,4.2,(0,),1); m.isl(30,20,4)
gates(m,3,.2); m.hop('crumbling',3,4,4,4.2,0,(2,-2),1); flames(m,4,.4); m.isl(36,24,4,hills=2,item=True)
m.field(4,4,4.5,3.6,.6); geysers(m,4,4,.5,4.2,(-2,2,0)); m.add('hammer',7,8,4.2); m.isl(30,20,4,item=True)
gates(m,4,.6); bounces(m,3,4.5,14,4.8,(-2,2)); flames(m,5,.7); m.isl(34,22,4,hills=2)
geysers(m,4,4,.8,4.2,(2,-2)); m.hop('crumbling',3,4,4,4.3,0,(2,-2,1),2); m.isl(28,18,4); spikes(m,.7); gates(m,3,.7); m.isl(30,18,4,item=True); m.hop('sliding',2,8,7,4.5); m.end()

# ==================== 11 to 15: long stretches, narrow floors, and no time to think. ====================

m=S('bottomless_shaft','Bottomless Shaft',CRYSTAL)
# Down one side of the shaft, and back up the other on things that won't stay still.
m.hop('crumbling',3,5,5,5.5,-3,(-2,2),1); m.add('hammer',7,9,5.5,-2); stompers(m,4,.4); m.isl(28,18,5,-2)
d=m.chain((0,),3); m.add('sliding',8,8,d,-2); saws(m,4,.6,4.4); m.hop('crumbling',2,4,4,5,-2,(2,-2),0); gates(m,3,.5); m.isl(34,22,5,-3,hills=2,item=True)
lifts(m,2,5,3); wheel(m,3,3.2,4,6,4,.5); merry(m,2,.5); blinks(m,3,4,.8,4,(-2,2)); m.isl(30,20,4,.5,item=True)
lifts(m,2,5,3.4); broadside(m,4,4,.7,4.2,(0,2,0,-2)); wheel(m,2,3.2,4,-5.5,4); lasers(m,.9); m.isl(30,20,4,hills=1)
bounces(m,3,4.5,16,4.2,(-2,2),2); merry(m,2,.9); rams(m,4,.7); m.add('crumbling',5,5,4.2,item=True); m.end(4)

m=S('stalactite_smash','Stalactite Smash',DEEP)
# The roof is coming down.
m.hop('hammer',3,8,8,.1); m.add('crumbling',5,5,4.4,item=True); wave(m,.3); m.isl(28,18,4)
stompers(m,5,.45); m.hop('hammer',2,5,8,4.4,0,(-2,2)); spikes(m,.7); m.isl(34,22,4,hills=2,item=True)
wave(m,.7); wheel(m,3,3.2,4.5,6); stompers(m,6,.8); rams(m,4,.6); m.isl(44,22,4,item=True)
m.ways(lambda: m.hop('hammer',3,16,14,4.2,0,(-12,),1), lambda: m.hop('hammer',6,6,7,.1,.2,(10,))); m.isl(30,20,4,1.2)
stompers(m,7,.8); m.add('crumbling',5,5,4.2); m.isl(28,18,4); spinner(m,.8); wave(m,1); m.isl(30,20,4,item=True); rams(m,4,.8); m.hop('hammer',2,6,8,.1,.2); m.add('crumbling',5,5,4.3); m.end()

m=S('grinding_gears','Grinding Gears',MINE)
# Inside the machine.
saws(m,4,.6); m.add('crumbling',4,4,4.3,item=True); spinner(m,.6); m.isl(28,18,4)
saws(m,4,.8,4,-2); belts(m,2,5.5); pinwheels(m,3,.7); m.add('crumbling',4,4,4.3); m.isl(36,22,4,hills=2,item=True)
treadmill(m,.8); wheel(m,3,3.2,4,5.5,4); spinner(m,.9,4,0,-1); stompers(m,6,.8); m.isl(30,20,4,item=True)
rams(m,4,.9); saws(m,5,.9,4,-2.5); merry(m,2,1); m.isl(32,20,4,1.5,hills=1)
pinwheels(m,4,.9); m.hop('hammer',3,6,7,.1,.2); treadmill(m,1); m.add('crumbling',4,4,4.3,item=True); spinner(m,1); m.end()

m=S('skyscraper','Skyscraper')
# Up, all the way.
for i,x in enumerate((0,5,0,-5,0)): m.add('crumbling' if i==3 else 'solid',6 if i>1 else 10,6 if i>1 else 10,2.8 if i else 1,1.4,x,item=i==4)
m.x=0; lifts(m,2,5,3); rams(m,4,.7); m.isl(28,18,3.5,1.2,item=True)
d=m.chain((-7,7),3); m.isl(20,16,d); lifts(m,2,5,3.4); cannons(m,5,.8); merry(m,2,.8); wheel(m,3,3.2,4,5.5,4); m.isl(28,20,4,1,item=True)
bounces(m,4,4.5,16,4.2,(-2,2),2); rams(m,4,.8); m.isl(28,18,4); lifts(m,2,5,3.4); stompers(m,6,.9); m.isl(30,20,4,1,item=True)
broadside(m,5,4,.8,4.2,(0,2,0,-2)); blinks(m,4,4,.8,3.9,(2,-2),.8); m.isl(28,18,4); lifts(m,2,4,3.4); cannons(m,6,1); m.isl(28,20,4,1,hills=1)
d=m.chain((0,),2); m.add('crumbling',6,6,d); planks(m,3,3,8,4,4,.8); rams(m,4,1); merry(m,1,1); m.end(4,1.5)

m=S('grand_finale','Grand Tour')
# A souvenir from everywhere, and each of them at its worst.
m.hop('hammer',2,8,10,.1); m.add('sliding',7,7,4.4,item=True); m.add('dogs',14,26,4); blinks(m,3,4.5,.6,3.9,(2,-2)); m.isl(32,20,4,hills=2)
glass(m,3,2); bounces(m,3,4,14,5,(-2,2)); boulders(m,.7,5); m.isl(30,18,4,item=True); saws(m,4,.9,4); gates(m,3,.9); m.isl(34,22,4,hills=2,item=True)
m.hop('fan',2,4,10,4.4); cannons(m,5,.9); blinks(m,3,4,.9,4,(2,-2)); wave(m,.9); m.isl(30,20,4,item=True)
d=m.chain((0,),2); m.add('sliding',7,7,d); ice(m,.9); rink(m,1); geysers(m,4,4,.9,4.2,(-2,2,0)); m.isl(34,22,4,hills=2,item=True)
lifts(m,2,5,3.2); lasers(m,1); wheel(m,2,3.2,4,-5.5,4); stompers(m,6,.9); spinner(m,.9); m.isl(30,20,4,item=True)
treadmill(m,.9); rams(m,4,.9); m.isl(28,18,4); m.hop('crumbling',3,4,4,4.3,0,(-3,3)); flames(m,5,.9); pinwheels(m,3,.9); m.end()

# ==================== The final: hard from the first jump to the last, and nearly twice as long. Each stretch is short enough to learn, and none can be rushed. ====================

m=S('heart_of_the_mountain','Heart of the Mountain',('crystals','crystal_pink','mushrooms','lantern','bones'))
# The gates: in past the guns and the stompers.
m.hop('hammer',3,6,7,.1,.2); cannons(m,6,.95); blinks(m,3,4,.9,4,(-2,2)); m.isl(28,18,4,item=True); stompers(m,7,1); spinner(m,1); m.isl(28,18,4,item=True)
# The forge: fire, and belts that bring you back to it.
gates(m,4,1); saws(m,5,1,4,-2.5); m.add('crumbling',4,4,4.3); geysers(m,4,4,1,4.2,(0,-2,2)); m.isl(28,18,4,item=True); treadmill(m,1); flames(m,5,1); m.isl(30,20,4,hills=1,item=True)
# The frozen lake.
ice(m,1); rink(m,1); rams(m,4,.9); m.isl(28,18,4,item=True); lasers(m,1,4,24,True); pinwheels(m,3,1,4,'ice'); m.isl(30,20,4,hills=1,item=True)
# The climb.
lifts(m,2,4.5,3.4); merry(m,2,1); wheel(m,3,3.2,4,5,4); m.isl(28,18,4,1,item=True); bounces(m,4,4,16,4.2,(-2,2),2); broadside(m,4,4,1,4.2,(2,-2)); m.isl(30,20,4,1,hills=1,item=True)
# The heart: one of everything, and no way round.
glass(m,2,3); wave(m,1); boulders(m,1); m.isl(28,18,4,item=True); spinner(m,1,4,0,-1); blinks(m,3,4,1,4,(2,-2)); spikes(m,1); pinwheels(m,4,1); m.hop('hammer',3,5,7,.1,.2); m.add('crumbling',4,4,4.3); m.end()

p=os.path.join(os.path.dirname(os.path.abspath(__file__)),'../core/Runtime/Resources/sections.txt'); s=open(p,encoding='utf8').read(); head=s[:s.index('\nsection ')]
open(p,'w',encoding='utf8',newline='\n').write(head+"\n"+"\n\n".join(OUT)+"\n")
