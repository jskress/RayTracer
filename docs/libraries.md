## Using Libraries

A **library** is a file of ready-made, named definitions — materials, pigments, interiors and
the colors and numbers they lean on — that a scene may draw from without carrying the
definitions itself.  A scene reaches into one with `import`:

```
import 'golds' { Gold3CMaterial }

sphere { material Gold3CMaterial }
```

Where [`include`](scene-files.md#including-other-files) brings in everything a file has, an
`import` brings in only the names you list and leaves the rest of the library out of scope —
which matters, because a library may hold a hundred materials and a scene will almost never
want more than a few.  The `import` statement itself is covered in
[Scene Files](scene-files.md#importing-from-a-library); this chapter is about the `libraries`
verb, which makes, lists and removes the libraries you import from.

The one you are most likely to want holds the textures POV-Ray ships with, converted and
brought across:

![Materials imported from converted POV-Ray libraries](images/figures/lib-textures.png)

Every material in that scene — the woods, the metals, the glass and the stone — came from a
library and was named, not written.  The whole scene is
`gallery/POVRay/library-textures.igl`.

### Libraries That Come With It

Some libraries ship with the ray tracer.  They are not there until you ask for them:

```bash
dotnet run -- libraries --install
```

That copies them into your library set, and says which it wrote.  It is a thing to ask for rather than
something that happens the first time you render, because writing into your home directory unbidden is
a surprise that is hard to undo — and because a verb can be run again after an update, which a
once-only step at first run cannot.

**A library you already have is left alone.**  If a name is taken, the install keeps yours and says so;
`--overwrite` replaces it.  So a sky you have tuned to your liking survives a new release of the ray
tracer, and the shipped ones are a starting point rather than something imposed.

**Add `--dry-run` to find out first.**  It says which libraries would be installed, which would be
replaced and which kept, and writes nothing — so `--install --overwrite --dry-run` answers the one
question worth asking before an overwrite: what of yours it would replace.

#### Daylight

The first of them was `daylight`, and it exists because the sky in this ray tracer is a real
one — it works out the color of every part of the dome from the way air scatters sunlight.  That is
what makes it look right, and it is also what makes it awkward, because the numbers it wants are the
ones nobody can guess.  Nobody knows what turbidity they want.  Everybody knows what a clear morning
looks like.

```
import 'daylight' { GoldenHour, GoldenHourLight }

background GoldenHour
light GoldenHourLight
```

| | |
| --- | --- |
| `ClearMorning` | Mid-morning, sun well up, air washed clean. |
| `ClearNoon` | Overhead and unforgiving; shadows fall almost straight down. |
| `ClearAfternoon` | Mid to late afternoon, sun well down but nowhere near going. |
| `LateAfternoon` | Later still: shadows long, but an hour short of turning gold. |
| `SoftAfternoon` | The same hour with more in the air, and a softer edge to every shadow. |
| `GoldenHour` | An hour before sunset, long shadows and a warmth in the light. |
| `Sunset` | The sun on the horizon, most of its light gone red on the way. |
| `HazyAfternoon` | Hot and thick, every edge softened and the blue washed out. |
| `WinterSun` | Low and cold, bright without being warm. |
| `Overcast` | Flat and shadowless, made rather than derived — see below. |
| `Dusk` | After the sun has gone, what light there is coming from everywhere. |

**Each is two names, and you want both.**  A sky is what you look at; the light it casts is a separate
thing, and taking one without the other gives a picture that disagrees with itself — a scene with no
sky light quietly keeps the flat `ambient` guess that a sky light exists to replace.  So every
`GoldenHour` has a `GoldenHourLight` beside it.

**They may be adjusted where they are used**, the same as any named thing, so a name is a starting
point and not a straitjacket:

```
light GoldenHourLight { samples 64 }
```

**Two of them are not physical skies at all.**  `Overcast` and `Dusk` are gradients, because a real sky
with the sun taken out of it is not the same thing as a cloudy one: cloud spreads the sun's light
across the whole dome rather than hiding it, so the honest way to get an overcast day is to paint one.

**Every one of these skies that has a sun has it on the `+Z` side.**  That is worth knowing before you
place a camera, because the consequence is invisible until you render: a wall, a row of buildings or a
face of anything that points toward `-Z` is in shade under all nine of them, and a camera sitting out
at `-Z` looking back — which is the usual place to put one — sees the shaded side of everything.  The picture
comes out a silhouette, and nothing in it says why.

The sun's direction is worked out from its `elevation` and `azimuth`, and the azimuth runs the way a
compass does with `-Z` for north:

| Azimuth | The sun lies toward |
| --- | --- |
| `0` | `-Z` |
| `90` | `+X` |
| `180` | `+Z` |
| `270` | `-X` |

The stock azimuths run from `110` to `268`, which is the half of the compass between `+X` and `-X`
passing through `+Z` — morning on one side, evening on the other, and none of them behind you.

**So each sky also comes as a `…From(azimuth)`, and that is the one to reach for.**

```
import 'daylight' { ClearAfternoonFrom, ClearAfternoonLight }

background ClearAfternoonFrom(40)
light ClearAfternoonLight
```

The reason there is a whole second set of names is worth stating, because it is a real distinction and
not a convenience.  Elevation is the hour, turbidity is the air and brightness is the exposure — all
three are properties of the *day*, and belong to a sky's name.  Azimuth is not: it is a property of the
**composition**, set by which way the subject faces and where the camera stands.  Welding it into a name
means the name only serves scenes that happen to face the right way, and since every stock azimuth here
faces `+Z` while the [buildings](#buildings) face `-Z` and the [vehicles](#vehicles) and
[trains](#trains) face `+X`, that was every scene in the gallery.  They all wrote their own skies
instead, which is what this section used to advise — and the library stopped growing as a result.
`ClearAfternoon` and `SoftAfternoon` are two skies that came back out of those hand-written ones.

**Which azimuth?**  Point it at the face you want lit and swing it thirty or forty degrees off, so the
light rakes across the subject rather than flattening it.  For something facing `-Z` that is an azimuth
around `30` to `50`; for something facing `+X`, subtract ninety.  A sun directly behind the camera lights
everything and models nothing.

`Overcast` and `Dusk` have no `…From` because they have no sun in them; there is nothing for an azimuth
to mean.  And writing a sky out by hand is of course still there when you want an hour the library does
not have:

```
MyMorning = pigment physical sky { sun elevation 30  sun azimuth 20  turbidity 2.2  brightness 3 }
```

#### Trees

```
import 'trees' { Elm }

object Elm(9)
object Elm(7, 'autumn')          { translate X 12 }
object Elm(8, 'winter', 4)       { translate X -12 }
```

| | |
| --- | --- |
| `Elm` | Reaching, the limbs sweeping up and out into a crown wider at the top. |
| `Oak` | Heavy and broad, its crown in clumps on long limbs thrown sideways. |
| `Birch` | Slender, pale-barked, dividing into finer twigs than the others. |
| `Maple` | Rounded and full, and the biggest leaves here — which is what makes its autumn read from further off than the others. |
| `Beech` | A broad dome on a short, smooth gray trunk. |
| `Poplar` | The narrow one: a column to the ground, its limbs held close to the leader, for a windbreak or an avenue. |
| `Aspen` | Tall and narrow too, but a slender pale trunk under an oval crown. |
| `Willow` | Curtains of foliage hanging from arching limbs. |
| `Fir` | A conifer: a cone of drooping boughs to the ground.  Evergreen, so spring, summer and autumn are the same tree — but ask one for winter and snow lies on its shoots. |
| `Pine` | The other conifer, and the other way round: a long clear trunk with the whole crown at the top.  A fir is a cone to the ground; a pine sheds its lower branches as it grows. |
| `UmbrellaPine` | Rome's pine: a bare trunk, forking high up under one broad, flat dome of needles. |
| `Cypress` | The Italian cypress: a dark spindle, clothed to the ground. |
| `Snag` | A dead tree, standing.  Bare in every season, because that is what dead means. |
| `Palm` | A bare leaning trunk with the whole of its foliage in one fountain at the top. |
| `FallenLeaf` | One leaf off a tree, for a swarm to throw down or a lawn to be strewn with. |

Three numbers, of which only the first is required: **how tall**, **what time of year**, and **which
tree of that kind**.

`FallenLeaf(species = 'oak', season = 'autumn', variant = 1)` takes the species first instead (`'oak'`,
`'birch'`, `'maple'` and the rest) and is **one leaf the size a leaf is**, its color turned by the season
and the variant: the tree's own leaves are drawn several times larger, so that a crown reads from across a
field, and a leaf that size on a lawn reads as a dinner plate.  It lies across X and Y, thinnest along Z, and is
drawn about its middle, so a [swarm](animation.md#swarms) tumbles it about its middle and lays it flat when it
lands; laid on the ground by a field, give it `rotate X 90`.

**Height is what you would measure** — `Elm(9)` stands about nine units high.  That is worth saying
because the obvious alternative is for the number to mean the trunk, and then nobody can picture it.

**The season is a word**: `'summer'`, `'autumn'` (or `'fall'`), `'winter'`, or anything else for
spring.  A winter tree has no leaves at all and shows the shape they were hanging on.

Six of them say nothing with it, or nearly, and each for its own reason.  A `Palm` sheds and grows
fronds the year round rather than by the calendar; a `Snag` is dead, and dead is bare in January and
July alike; and a `Fir`, a `Pine`, an `UmbrellaPine` and a `Cypress` do what an evergreen does, which is
three seasons the same and snow in the fourth.  They all take the word anyway, so a scene that sets its
season in one place can hand it to everything.

**Every tree here but the palm is grown, not built.**  Each is given room — a crown of a few
overlapping balls placed by the variant, or for a fir a cone — and a [grown tree](advanced-surfaces.md#grown-tree)
fills it by drawing its twigs toward points scattered through it.  No two forks divide alike, branches
crowd where the crown is full and stretch where it is thin, and the outline is the room.  What makes one
species another is that room and how far its points reach: an oak's reach far, so a few long limbs sweep
out through clumps; a birch's barely at all, so it divides finely.  A willow hangs its leaves from its
twigs in strands; an evergreen's are needled shoots, which take snow on top.  The palm is still
built, because a palm never branches — there is nothing in one trunk and a fountain of fronds for a
crown of points to grow.

Until 2026-10-22 the others were built too: a limb, and three smaller limbs on its end, all the way
down, every fork dividing the way every other fork did.  Next to grown trees they read as diagrams of
trees, which is why they went.

**The variant is which tree of that kind you want.**  The same numbers always grow the same tree, down
to the last twig — today, next year, and in every frame of an animation.  Change it and you get a
different tree of the same species, which is what a row of them needs, since three identical elms read
as a diagram rather than a hedge:

```
for tree in [0, 5] {
    object Elm(8 + random(tree) * 3, 'summer', tree) { translate X tree * 7 - 17 }
}
```

The library keeps its own workings.  A scene that imports `Elm` does not also inherit the dozen
functions and primitives an elm is grown from — see
[Importing from a library](scene-files.md#importing-from-a-library) for the rule, and for the one
exception: the barks are materials, and a material is looked up where it is *used*, so `TreeElmBark`
and its siblings do arrive.  They carry the prefix so they will not collide with anything of yours.

#### Undergrowth

```
import 'undergrowth' { Grass, Boxwood, Lavender }

Lawn = path { move to -5, -5  line to 5, -5  line to 5, 5  line to -5, 5  close }

object Grass(Lawn)
object Boxwood(1.2, 'winter')    { translate X 3 }
object Lavender(0.8, 'summer', 4) { translate X -3 }
```

The `trees` library gives a scene its trees and leaves them standing on a flat green plane.  This one
is the rest of it — the grass underfoot and the shrubs between, which is most of what separates a
picture of some trees from a picture of somewhere.

| | |
| --- | --- |
| `Grass` | An area of it, filling any outline you draw. |
| `Tuft` | One clump on its own, for putting somewhere in particular. |
| `Boxwood` | A dense clipped dome, grown as the trees are: twigs filling a dome from a short stem, each ending in a spray of small leaves.  Evergreen, so like the fir it takes snow rather than ignoring winter. |
| `Bramble` | Arching canes with leaves along them; berries in autumn, bare canes in winter. |
| `Lavender` | A mound of fine stems, in flower through the summer and cut back by winter. |
| `Fern` | Fronds rising from one crown and arching over.  A woodland floor without them reads as a lawn under trees. |
| `Reed` | Tall stiff blades and a seed head, for a margin or a ditch.  `Reeds` fills an outline with them. |
| `Stalk` | One stalk of wheat with its ear.  `Wheat` fills an outline with them, in drills. |
| `Wildflower` | A stem, a nodding ring of petals and a heart.  The tint is a color you hand it. |

**The first three arguments mean what they mean everywhere else** — how big, what time of year, and
which one of that kind — so a scene that has planted an autumn stand can plant autumn undergrowth
beneath it without learning a second set of habits.  Only the first is ever required.  For `Grass`
"how big" is an outline rather than a number, since an area has a shape as well as a size.

**A square is the wrong shape surprisingly often**, and for a long while the choice was a square or a
circle.  Anything laid against anything else — a verge along a road, a roundabout's island, the ground
a building does not stand on — had a patch overhanging its neighbor at the corners or leaving bare
ground short of it, and for a square no size does neither: its corners are always 1.41 times its
half-width out from the middle.  So `Grass` takes the shape it is to fill.

The outline is read on the X/Z plane, and holes in it are holes in the grass — which is how you keep a
sward off a scree, or off the footings of a building.

The obvious repair, before this, was to intersect a square patch with something, and that does not work
at all.  A patch of any size is hundreds of separate tufts, and a `CsgSurface` — unlike a `Group` — has
no bounded traversal for a shadow query, so every shadow ray walks every tuft with no distance pruning
whatever.  Under a sky light a modest patch had not finished rendering after **ten minutes**.  Deciding
each tuft as it is placed costs nothing, which is what a `field` does.

**What a season does differs by plant**, as it does in a garden.  Grass goes tawny and then to pale
straw, and lies down as well as changing color.  A bramble turns, fruits, and finally stands as bare
canes.  Lavender flowers, fades, and is cut back.  A boxwood is evergreen and does what the fir does:
three of its four seasons look alike, and in winter it takes snow.

**Height is the setting that matters most**, and not for the reason you would guess.  A blade of grass
is about a fortieth of its length across, which is right — and it means ankle-high grass seen from
across a field has blades a third of a pixel wide.  A blade thinner than its pixel does not draw as a
blade; it draws as a speck, and a field of specks draws as wire wool.  Knee-high grass in the same
picture reads immediately, and costs *less*, since taller tufts stand further apart.  If a patch looks
like static, make it taller before you make it denser.

**Grass is the one thing here that can make a scene slow**, and it is worth saying so plainly rather
than leaving it to be discovered.  A blade is a ribbon of four patches, a tuft is ten blades, and an
area of it is a tuft every fifth of a unit in both directions — so a lawn eight units square stands
about sixteen hundred tufts.  Two things make that affordable.  **Eight tufts are built, and every
place stands one of them**, turned any way and sized up or down by a quarter, so a lawn of any size
costs eight tufts to make: a patch twenty units square sets up thirteen times faster and in under a
third of the memory than when every tuft was built its own, and looks the same.  And a group arranges
its own children into a hierarchy, so a ray that reaches the ground asks about a handful of boxes
rather than every tuft in the patch.  `Reeds`, `Wheat` and `Scree` are built the same way.

A [sky light](materials.md) is the other half of any grass bill.  It works by looking at the dome from
many directions at every point it lights, and every one of those looks has to get out through the
grass, so the sample count is most of the render time in a scene like that.  Turning it down where it
is used costs less than it sounds — grass has no large flat surface for the grain to show on.

`Grass` takes two more numbers after the usual three — **how tall** its tufts stand, 0.3 unless said, and
**how thickly**, 1 unless said — and they come *after* rather than among them precisely so the first
three keep their meaning:

```
object Grass(Lawn, 'summer', 1, 0.3, 0.5)  // half the density: a quarter as many tufts
```

The tufts stand about 0.63 of their height apart, over the density, so halving the last one quarters the
count, since the tufts thin out in both directions at once.  Grass seen from across a field does not
need what grass seen from a foot away needs.  `Reeds` and `Wheat` take the same two, at a height of 1.8
and 1.1 unless said.

**Three of these fill an outline, and the jitter is what tells them apart.**  `Grass` and `Reeds` want
most of a cell of it, because a lattice is the one thing that gives an area of either away.  `Wheat`
wants almost none: a crop is *drilled*, and the rows are the whole look of one.  The same clause, at
opposite ends of its range.

```
Verge = path { move to -9, -1  line to 9, -1  line to 9, 2  line to -9, 2  close }
Drill = path { move to -9, 4  line to 9, 4  line to 9, 16  line to -9, 16  close }

object Reeds(Verge, 'summer', 3, 1.7)
object Wheat(Drill, 'summer', 5, 1.1)
```

**A wildflower takes a color rather than a season**, which is the one place this library breaks its own
habit.  It has to: the point of a bank of them is that no two are the same, and that means the tint
comes from the copy's own number — so a `field` of them reads
[`index in n`](advanced-surfaces.md#field) and hands the number on to whatever mixes the color.

```
primitive Bloom(n) -> group {
    return group { object Wildflower(0.3 + random(n, 1) * 0.2,
                                     [0.5 + random(n, 2) * 0.4, 0.3, 0.4 + random(n, 3) * 0.5], n) }
}

field { of Bloom(n)  within Verge  spacing 0.4  jitter 0.9  index in n }
```

#### Climbers

```
import 'climbers' { Ivy, Creeper }

cube { scale [3, 1.5, 0.2]  translate [0, 1.5, 0.2]  named 'wall' }

object Ivy('wall', 2.5) { translate [-1, 0.05, -0.03] }
object Creeper('wall', 2, 'autumn') { translate [1.5, 0.05, -0.03] }
```

Plants that climb what they are given.  Each is a [grown tree climbing a surface](advanced-surfaces.md#climbing-a-surface):
points spread over the whole of the surface named, and stems growing toward them along it from the
place nearest where the plant stands — up a face, into the reveal of a window, round the corner of a
house, over the top of a wall and down its far side.

| | |
| --- | --- |
| `Ivy` | English ivy: evergreen, dark glossy lobed leaves on short stalks, shingled flat against the wall.  In winter a third of its leaves bronzed by the cold, in spring a third fresh and pale. |
| `Creeper` | Virginia creeper: five leaflets on long stalks, standing further out and further apart.  Green in summer, crimson, scarlet and wine in autumn, bare in winter. |

**Stand it at the foot of what it climbs**, a few centimeters off the surface: it grows from the nearest
place on it, and is refused if there is none within its reach.  What it climbs has to stand beside it,
named, in the same group or both at the top of the scene.

**They take the name of what they climb first**, then **how far it has spread** — the longest its stems
run from its root, in meters, 3 unless said — and then the two things every plant in these libraries
takes, in the same order and with the same meanings: what time of year, and which one of that kind.
Only the name is required.  A young plant covers a meter or two about its foot; an old one, the house.

**The edge is ragged, as a real one's is.**  Cut off at a distance, a climber's edge would be a neat arc
round its root; instead its points thin away with distance, raggedly, from two fifths of the spread
on, so it stands as a dense mat that breaks up toward its edge into a few long shoots running on ahead.

**A climber grows wherever its points are, and they are wherever the surface is.**  A window or a door
drawn on the face of a wall has wall behind it, and ivy grows over the glass; cut the opening through
the wall, with the dark of the room behind, and the climber goes into the reveal and leaves the opening
clear.  To keep one to part of a wall, add a limit to the call — `object Ivy('cottage', 3) { below 2.98 }`
keeps it under the eaves — as any [climbing tree's limits](advanced-surfaces.md#climbing-a-surface) do.

**Everything is in meters**, as a leaf is the size a leaf is: whatever the wall, the leaves and stems
are drawn at their own size.  An ivy spread three meters, its twenty-seven thousand leaves included,
grows in under a second.  `gallery/Local/countryside/an-ivy-clad-cottage.igl` grows both over a cottage
corner and its garden wall.

#### Rocks

```
import 'rocks' { Boulder, Scree }

Slope = path { move to -3, 1  line to 3, 1  line to 3, 7  line to -3, 7  close }

object Boulder(1.2)
object Scree(Slope, 'winter')
```

The other two libraries grow things.  This one is what they grow among, and it is the last thing a
piece of ground needs before it stops looking swept.

| | |
| --- | --- |
| `Boulder` | One big weathered stone, lumpy all over.  The expensive one — see below. |
| `Cobble` | A smaller stone with flat faces, knocked off something bigger.  Cheap. |
| `Scree` | An area of cobbles, thrown down thickly, filling any outline you draw. |
| `MossyBoulder` | A boulder with moss on its top and down its shaded side, in patches. |
| `MossyCobble` | A cobble capped with moss. |
| `DryStoneWall` | A wall of stones laid without mortar, battered in toward its coping of stones on edge. |
| `Rubble` | A heap of broken stone, whole stones tumbled on one another. |

**The season does one thing here, and it is winter.**  A rock is not deciduous, so three seasons of
the four are the same stone; in winter snow lies on top of it, as it gathers on the fir and the
boxwood.  That is all the word does, and it is asked for anyway so a scene that sets its season in one
place gets rock agreeing with the grass around it.

**There are two kinds of stone for a reason.**  A rock is a shape problem before it is anything else:
what gives one away instantly is a silhouette that is too regular.  A sphere reads as a ball from
every angle and no amount of coloring the surface repairs it, because the outline is what the eye
checks.

So a `Boulder` is an [isosurface](advanced-surfaces.md#isosurface) — a ball with noise subtracted from
its radius, which gives an outline irregular in the way stone is.  That is the real thing at the real
price: an isosurface is *marched* along the ray rather than solved for, and sixty-four of them
measured about twenty times what sixty-four spheres cost.  A `Cobble` is a sphere with flat faces cut
off it by a couple of turned cubes — all analytic, nothing marched — which reads as broken stone
rather than weathered stone, and measured about four times a sphere rather than twenty.

That is the same division `undergrowth` makes between `Tuft` and `Grass`: the careful expensive one
for the few you look at, the cheap one for the many you do not.  A picture wants some of each.

**The moss is [hair](advanced-surfaces.md#hair)**, grown over the stone where it faces up and in
patches that differ from one variant to the next: a centimeter and a half of it, its fronds thicker than
real ones and fewer, so that it covers the stone as a cushion does without costing millions of strands.
The mossy two take a fourth argument, the way the stone's shaded side faces, which the moss creeps
furthest down — `[0, 0, 1]` unless said, so the side away from a camera looking along +Z.  A stone mossed
evenly all over reads as a stone painted green, which is why the patches are there.  In winter the snow
lies on top of the moss rather than the moss growing through it.

Growing the moss costs a few seconds a boulder, the most of it marching lines through the isosurface to
find where it grows; a cobble is quicker.

**`Scree` fills an outline, exactly as `Grass` does**, and for the same reason: stone runs out where a
slope runs out, not along a line at right angles to another line.  Draw the outline for a heap and
draw a hole in the grass to match, a little smaller, and the stones run in under the grass at the
edge instead of leaving a bare ring between them.

So its first argument is the outline rather than a size, and like `Grass` it takes two more after the
usual three: **how big a stone is**, roughly how far across, 0.3 unless said — each place stands one from
about half that to a third over it — and **how thickly they lie**, 1 unless said.  The stones stand a
stone and a quarter apart over the density, so `Scree(Slope, 'summer', 1, 0.3, 2)` lays four times as
many.

##### What makes a shape into stone

The shape argument above cuts both ways.  A good outline does not save a bad material: these rocks had
the right silhouette from the start and still read as pale plastic, and it took three separate faults
to fix.

**The color map's stops have to sit where the pattern's values actually fall.**  It is natural to
write a map from nought to one, and quite wrong for `granite`, which is a sum of six octaves of
`|0.5 − noise|`.  Measured over sixty thousand points it runs **0.017 to 0.684, mean 0.232, with 99.2%
of it below 0.5** — so stops at 0.0, 0.5 and 1.0 squeezed every stone into the gap between the first
two colors.  An intended spread of 0.26 to 0.49 arrived as 0.28 to 0.36: a third of the contrast that
was written, and all of it in the pale middle.  Each rock came out a single flat tone, which is most of
what made them look like putty.  The stops now sit at granite's 1st, 25th, 50th, 75th and 95th
percentiles, and the speckle arrives.

**Stone is darker than it seems it should be.**  Dry granite returns about a fifth of the light that
falls on it, and basalt less; the old middle tone of 0.32 was concrete.  Under a warm sky a too-bright
gray does not read as pale stone but as pale *plastic*, and it takes the sun's color with it — which is
where the yellow cast came from.

**A gathered highlight is the strongest plastic cue there is.**  `specular 0.10` at `shininess 22` is a
soft collected sheen, and a collected sheen sliding across a smoothly shaded form says *coated*.  Stone
scatters off a surface rough far below the scale of anything modeled, so what comes back is broad and
dim: `specular 0.03` at `shininess 9`.  The ambient came down with it, from 0.16 to 0.06 — a sixth of
the light arriving from nowhere in particular was lifting the crevices to the same tone as the faces,
flattening the very shading that says *rough*.

**`DryStoneWall(length, height, season, variant)` and `Rubble(size, season, variant)` are stone that
has been worked by hand, or brought down.**  Both are a [fracture](advanced-surfaces.md#fracture): a
solid broken into pieces, every stone the part of it nearest one seed, so the stones fit together as
laid stone does, each worn round at its edges and turned a degree or two.  A wall is broken stretched
along its length, so its stones lie in rough courses, lengthwise, as a waller lays them; it leans in on
itself from a foot wider than its top, and is capped with a row of stones set on edge across it.  Its
height is to the top of that coping.  Between its faces is a dark hearting of small stone: without it
the wall is a sieve, daylight showing through every joint, and its joints came out pale where they
should be the darkest thing on it.  A heap of rubble is broken *whole* — never cut by the mound it
fills, but made of the stones whose middles fall inside it — so its outline is whole stones lying where
they fell rather than a smooth mound cracked.  Both are laid from four stones, gray, buff, blue-gray
and brown, each in a grain of its own; both take snow in winter.

#### Fire

```
import 'fire' { Campfire }

object Campfire(1.4) { translate [3, 0, -2] }
```

| | |
| --- | --- |
| `Flame` | One flame on its own.  The first number is how tall it stands. |
| `Campfire` | Logs, coals between them, and flames over the lot.  The number is how far across. |
| `Torch` | A shaft with a flame at the top of it. |
| `Embers` | Coals with no flame left, for a fire going out. |

**These take two numbers, not three.**  Everything else in these libraries takes a season second, and
fire does not, because fire does not have one.  A word taken and ignored is worse than a word not
asked for: it says the library thought about the question when it did not.

##### What makes a pile of tubes into a fire

**A fire is built, and how it is built shows.**  The logs here lie two across the bed with four leaning
in over them, bases out on the ground and tips gathered above the middle.  The first version made a
*starburst*: each log was a vertical tube with its base at the origin, tilted and then swung round, and
rotating about the origin holds the base still while the tip swings out — so six logs came out with
their ends meeting in the middle and their far ends radiating like the spokes of a wheel, lying only
28° off the ground besides.  A leaning log is the other way about, so each is now given its two ends
directly rather than rotated into place: it says what is meant, and it cannot swing the wrong end.

**Bark, not a flat brown.**  A log of one uniform color is a dowel — nothing about its surface says
wood, so the eye reads the shape alone, and the shape of a tube is a tube.  The bark is a
[`crackle`](pigments-and-patterns.md#continuous-patterns) pigment, which is a web of cracks between cells and
therefore exactly the right pattern, with its stops set at crackle's own percentiles rather than spread
over nought to one.  Scale matters more than it looks: at cells a third of the log's diameter it read
as a pineapple, and a log wants twenty or thirty cells round its circumference.

**And the coals have to be above the ground.**  `FireBed` is a slab in the *floor* of its shell — its
density only rises above nought in the bottom sixth — so a shell that is scaled flat and then lifted by
half of that scale puts the whole glowing part underground.  `Embers` did exactly that, and rendered
faithfully as unlit dirt.  Being a slab, it is also thin, and what a medium gives back is emission
times density times the distance a ray travels through it: a coal bed crossed in a tenth of a unit
needs several times the density of a flame crossed in three tenths, or it comes out too faint to find.

**Put a fire in a scene and the scene is lit.**  There is nothing to place beside it and nothing to
keep in step: the stuff a flame is made of gives off light where it is, and that light falls on the
ground, casts shadows, and carries the flame's own color with it — see
[a surface that gives light](surfaces.md#a-surface-that-gives-light).

That was not always so.  Until it was, every fire needed a lamp written beside it and moved with it,
and this library shipped `CampfireLight` and three siblings for the purpose.  **They are gone.**  A
scene that used them should delete the line.

**How bright a fire is, is not a setting.**  It follows from what the flame is made of and how big it
is, falling away as the square of the distance.  If a fire lights too much of a picture, the honest fix
is a smaller fire.

**A flame is a medium, so it is walked along**, and what it costs is how many places along each
crossing the renderer stops to ask.  That is scene-wide and the library cannot set it:

```
context { medium samples 120 }
```

Sixty does for a flame across a room; a hundred and twenty for one filling the frame.  Too few and a
flame comes out grainy, at a dozen plainly so, though its color and its brightness stay right.

**Two glowing volumes may overlap; three may not.**  Each shell a ray crosses spends one of the four
refractions the renderer allows unless a scene asks for more with a
[`trace depth`](context.md#trace-depth), and a ray that runs out comes back black wherever the stuff
inside is thin.  That is why a campfire here is one shell whose density describes the coals and all
three flames together, rather than four shells stacked — which is also cheaper, since a ray crosses one boundary
instead of eight.

#### Explosions

```
import 'explosions' { Explosion, Debris, Sparks }

context { medium samples 80 }

object Explosion(7, -0.5)
object Debris(7, -0.5)
object Sparks(7, -0.5)
```

| | |
| --- | --- |
| `Explosion` | The fireball and the smoke it turns into. |
| `Debris` | What the blast throws: rock and earth on the ground, scraps of hull in space. |
| `Sparks` | Burning flecks, thrown faster and farther than the debris, and gone in a second. |
| `Smoke` | A column of smoke on its own, from a wreck still burning.  The number is how tall it stands, in meters. |

**A blast is three pieces, and they take the same four values**, so a scene writes them alike three times:

| | |
| --- | --- |
| How big | The fireball's radius once it has grown, in meters.  The debris and the sparks are thrown as far as a blast that size throws them. |
| When | The moment of the blast on the scene's clock, in seconds, as a [swarm](animation.md#swarms)'s `burst at` is.  Before it there is nothing; after it the blast plays out as `time` runs. |
| Where | `'ground'`, unless said, or `'space'`. |
| Which | A whole number, 1 unless said.  Two blasts with the same one are the same blast twice. |

**A still's clock stands at nought**, so a still of a blast half a second old says it went off half a second
before: `-0.5`, as above.  In an [animation](animation.md) the same numbers play it out, so `Explosion(7, 2)`
goes off two seconds in.

**Three pieces, not one, because two of them are swarms.**  A swarm must stand at the top of a scene, so the
debris and the sparks cannot be part of the explosion; they are written beside it and stand where it does.  Place
all three alike, with the same `translate`.

##### A blast on the ground

**The fireball grows in a few tenths of a second and then rises**, slowing in its growth as it climbs.  How long
it takes to grow, how long it burns and how fast it climbs all go with its size, so a big blast is slow and a small
one quick.

**Its light follows its density.**  The fireball is a medium whose [light is read by how much of it there is at a
place](scene-files.md#a-medium-whose-light-follows-its-density): the thick hearts of its billows burn yellow, the
thinner stuff round them orange and red, and where it thins to nothing there is only the soot.  With one color,
or a color by place, a thick glow shows its billows only at its edges.

**It cools as it rises**, its hottest colors going first, so it reddens before it goes dark — and what is left is
what it was always carrying: a dark cloud of soot and dust that goes on climbing and spreading, thinning as it
spreads, on a column of smoke drawn up beneath it.  The fire and the smoke are one stuff, in one shell, and the
smoke is the fire gone out.

**It lights what is round it**, in the colors it burns in, and less as it cools.  The rock and earth it throws
come down round it and lie where they stop; the sparks drift and go out.

**It lights things, or turns light aside, but never both at once.**  A glow that turns light aside is lit by itself,
from one place in it at each step of a ray, and at full size that comes out as a fine grain all through the
fireball.  So while it burns it turns nothing aside, and only once its glow is all but gone does the cloud turn
light aside and the sky light it.

##### A blast in space

**Nothing rises and nothing is left.**  The fireball swells faster, with no air to hold it back, burns out in a
fraction of the time, and thins as it swells until it is gone: it is burning gas, not soot, and there is no air to
hold a cloud together afterward.  The debris is scraps of hull, metal plates that tumble and catch the sun, and
both it and the sparks fly out every way and keep going.

**The scene must say there is no gravity:**

```
import 'explosions' { Explosion, Debris, Sparks }

context { gravity [0, 0, 0]  medium samples 80 }

object Explosion(5, -0.2, 'space')
object Debris(5, -0.2, 'space')
object Sparks(5, -0.2, 'space')
```

Gravity is the whole scene's to say, not a library's.  Left at the ground's, the scraps fall toward whatever
"down" the scene's space has, as if the blast were over the ground.

##### What a blast costs

A fireball is a medium, and a medium is walked along: how many places each crossing stops at is the scene's to
say, with `medium samples`.  Eighty does; with far fewer the billows come out grainy.  A blast at its brightest lights
everything near it from sixty-four places within it, which is most of what it costs: a frame of the gallery's
blast on open ground takes about eight seconds at 400 by 300 while it burns, and four to six once it has gone out
and is only smoke.  The gallery's blast in space fills more of its picture, and takes from fifteen seconds to
forty-five while it burns; once it has burned out it is not there at all, and costs nothing.

**Two blasts must not overlap.**  Where two glowing volumes' shells partly overlap, one cuts the other off flat
where it begins; a scene with several blasts keeps them apart.

##### Smoke on its own

```
import 'explosions' { Smoke }

context { medium samples 80 }

object Smoke(30)
```

A column of smoke rising from something still burning: narrow at its foot, widening by about ten degrees as it
climbs, as rising smoke does, bending over a little, and rolling upward as `time` runs.  It is soot mostly, so it is
dark, with a little dust in it so that the side the sun is on shows it.  It thins as it grows, so a ray across a tall
column meets as much soot as one across a short one.  The second number is its variant, which way it bends and how
its billows fall.

#### Buildings

```
import 'buildings' { House, Row, Tower }

object House(4)
object Row(5, 'winter')       { translate X 12 }
object Tower(14, 'summer', 3) { translate X -14 }
```

| | |
| --- | --- |
| `House` | One dwelling: plinth, brick walls, a boarded gable, a roof, a doorway and windows. |
| `Row` | Several houses joined shoulder to shoulder, as a terrace. |
| `Tower` | A taller block, bay after bay, with a parapet rather than a roof. |
| `Terrace` | Shops with flats over them, each its own height, brick, roof and paint — [built by rules](#built-by-rules). |
| `Apartments` | A block of flats over a base of banded stone, with balconies — built by rules. |
| `Chapel` | A nave and a tower with a clock, a belfry and a spire, in dressed stone — built by rules. |

The three numbers mean what they mean everywhere else — **how big**, **what time of year**, and **which
one of that kind** — and only the first is required.  For a `Row` the first number is **how many
houses**, since a terrace is counted rather than measured, and so it is for a `Terrace`, in shops.  For
`Apartments` it is **how many floors**, and a `Chapel` takes none at all.

**These face `-Z`**, which is the way a camera written the usual way is looking.  The windows, the door
and the sills are all on that face; the other three sides are wall.  Turn a building with `rotate Y` to
put its front where you want it.

**The season puts snow on the roofs**, and does nothing else, which is the whole of what winter does to
a building seen from outside.  A building is not deciduous; it takes the word so that a scene setting
its season once gets roofs that agree with its ground.

##### What makes a box into a building

This library exists because of a scene that failed at it.  `a-block-of-buildings` in the gallery raises
eleven towers out of one loop, and says of itself that they are *boxes with lights on, not
architecture*.  Four things do most of the difference, and all four are cheap:

**A plinth.**  A wall that meets the ground in a line reads as a sheet standing on grass.  A course at
the bottom, a little proud of the wall and a little lighter, is how a building sits down.

**Depth in the window.**  A rectangle of dark paint on a wall is a picture of a window.  What reads is
the *reveal*: glass set back, a frame standing proud around it, and a sill that overhangs and throws a
small shadow.

**An overhang.**  Eaves that reach past the wall lay a shadow line along the top of the facade.
Without it a roof looks glued on; with it the roof is clearly above and the wall clearly below.

**A top that is not a cut.**  A gable, or a parapet standing above the roof line.  A box ended flat at
the top is the strongest single tell that a thing is a box — which is why a `Tower` gets a parapet, and
why in winter its snow lies *across* that parapet rather than down inside it.  Snow inside a parapet is
invisible from any camera standing on the ground, and a season that cannot be seen is a word taken and
ignored.

**A wall made of something, and not all of the same something.**  A house wears brick — one of three, a
yellow stock, a red or a gray, picked by its variant along with everything else — and its gable is
boarded and painted above it.  That is what houses do, and it also puts a change of texture exactly
where the wall stops, which does more for the top of a facade than either material does alone.  A
`Tower` gets neither; a block in render or concrete is what a block is, and it keeps the two kinds of
building apart.

Both of those are patterns on a wall, and patterns on walls have traps in them.

**[A pattern is worked out in the surface's own
space](pigments-and-patterns.md#patterns-live-in-the-surfaces-space).**  A wall is a cube scaled
differently on all three axes, so a pattern laid on plainly comes out stretched by whatever those
numbers were — long flat bricks on the front and short tall ones on the end.  Dividing the scale back
out is what gives bricks of one size, and it is why the library's brick and boarding both have to be
told the wall they are going on.

**In a `union` or an `intersection`, the space that counts is the *leaf* the ray actually met**, not the
shape you wrote the material on.  A gable is an `intersection` of a turned cube with a thin one, and
sizing a pattern for the intersection rather than for the thin cube inside it gave bricks two and a half
times too long, plainly coarser than the wall below.  This is also why the boarding is written on the
thin cube alone and the sloping edges get flat paint: those edges belong to the *turned* cube, so boards
read in its space would run at forty-five degrees.

**`brick` lays joints in all three directions.**  A wall's face has one constant coordinate, so that
face either misses the joints running that way or lands squarely in one — and landing in one turns
*every other course of the whole face* to mortar, because those joints are staggered by course.  Worth
measuring rather than trusting: driving a house wall into its depth joints on purpose took the face from
twenty-two percent mortar to sixty-one.

What no amount of care will do is turn a corner.  Real brickwork toothes at a quoin, alternate courses
reaching round; a pattern is a lattice cut by the wall's faces, so courses line up in height all the way
round a house and the bond does not interlock where two walls meet.  At the distance a building is seen
from that is invisible, and it is the reason to reach for a pattern here rather than for geometry.

**A distant brick wall fades rather than bands.**  A lattice pattern — brick, checker, hexagons and their
kind — is averaged over the patch of surface each ray covers, so once a brick course falls below a pixel the
wall comes back as the mix of brick and mortar it is made of.  Sampled at a single point, as patterns were
when this library was first written, the lattice beat against the sample spacing and a distant terrace came
back covered in broad *curved* bands, which antialiasing could not average away and the adaptive sampler
subdivided at great cost; the remedy then was to stand houses close.  Now a wall may stand as far off as the
picture wants.

For the boarding the useful trick is that `linear Y gradient` is a **sawtooth** — it climbs from nought
to one over each unit and starts again — so one unit is one board and the color map is a cross-section
of it: bright at the proud bottom edge, receding up the face, dark in the last tenth where the board
above laps over.  The drop back to nought *is* the board line, and there is nothing to smooth out.

##### Built by rules

```
import 'buildings' { Terrace, Apartments, Chapel }

object Terrace(4)
object Apartments(5, 'winter') { translate X 30 }
object Chapel('summer', 2)      { translate X -28 }
```

The first three are put together a part at a time, every window placed by arithmetic.  These three are
not: each is a [shape grammar](advanced-surfaces.md#shape-grammar), a set of rules that divide a box into a
building — a lot raised into a mass, the mass into its faces, a face into floors, a floor into bays, a bay
into wall round a window — so a longer terrace has more shops rather than wider ones, a taller block more
floors, and the variant picks among the ways each rule may go: which shops are gabled and which flat
behind a parapet, how many floors each has, its brick and its paint, which side its door is on; whether a
block has balconies on every bay, every other one or none; which corner a chapel's tower stands at.  They
are measured in **meters**, as the vehicles and roads are, a floor three and a shop four and a half, and
they stand like the others: middle over the origin, front toward `-Z`.  The `a-high-street` scene in the
gallery is a street of them.

What the rules buy over arithmetic is **depth**.  A window is not stuck on a wall: its bay is split round
an opening and the opening set back into the wall, so every window has a reveal and throws a shadow down
one side; lintels, sills and string courses stand proud of the brick; a cornice reaches out over each
shopfront; balconies lay their railings' shadows down the face below.

**Their brick never lands in a joint.**  A grammar fills its parts with boxes in the building's own space,
so the brick runs on unbroken from one bay to the next — and so it is laid in meters, unscaled, a real
brick's 215 by 65 millimeters.  But a grammar's faces lie wherever its rules put them, so the trap above —
a face in a joint plane, every other course turned to mortar — cannot be dodged by shifting the pattern.
These bricks are a hundred meters deep instead, their depth joints fifty meters off, and a wall facing X
wears them turned a quarter: every face shows courses and brick ends, and none is ever in a joint.

**Winter is `weather { snow }`**, which lays snow whole over everything flat enough to hold it — the
roofs, the sills, the copings and the cornices — rather than slabs of white placed on each roof by hand.

#### Plans

Buildings that turn a corner, rather than buildings that are boxes.  A **wing** is one rectangular
block with its own ridge; a **plan** is a list of wings, and the library raises the building from it.

```
import 'plans' { Plan, NoDoor, FaceFront }

object Plan(list(
    //  wide  tall  deep  turn      x      z  door
    list( 3.4,  4.4,  5.6,    0,     0,     0, FaceFront),
    list( 3.0,  3.9,  4.6,   90,   3.0,   1.4, NoDoor)
))
```

| | |
| --- | --- |
| `Plan` | A whole building, from a list of wings. |
| `Wing` | One block of it: walls, gables, a roof, and windows wherever the plan leaves daylight. |
| `FaceFront`, `FaceBack` | The two gable ends, at `-Z` and `+Z` in the wing's own axes. |
| `FaceLeft`, `FaceRight` | The two long eaves sides, at `-X` and `+X`. |
| `NoDoor` | For a wing with no way in of its own. |

`Plan(wings, season, variant)`, and only the list is required.

**A wing is seven numbers in a list**, which is what makes a plan a table you can read down.  `wide`
is gable to gable, `deep` runs with the ridge, and `tall` is to the eaves with the ridge above them;
the sizes are the whole block, not half of it.  `turn` is degrees about `Y`, so a wing turned `90` has
its ridge running east and west.  `x` and `z` are where its middle stands.  `door` names the one face
the way in goes on, or `NoDoor`.

There is deliberately nothing here for two wings, three wings and so on.  The count belongs to the
plan rather than to the library, and a [list](scene-files.md#lists) is what lets it.

##### The windows are measured, not declared

Windows belong where there is daylight, and a wall buried in the wing next door must not have any.
Union two of [`buildings`](#buildings)' houses and the geometry comes out right while the windows
stare into the join — which is what this library exists to fix.

It fixes it by **asking**.  Every window, before it is placed, works out where its two ends stand in
the world, a hair proud of their wall, and asks the plan whether either of those spots is inside
another wing.  If either is, the window is left out.  So a wall that is half swallowed keeps the
windows on the half that shows and loses only the ones at the join, which is what a real building does
and what a whole-wall rule cannot do.

**Both ends, rather than the middle.**  A window is half a window wide either side of its middle, so a
wing whose flank runs out from under an opening leaves that opening half swallowed — and asking about
the middle alone answers *yes* or *no* to a question whose real answer is *partly*.  Asking at both
ends turns partly into no, and that is the difference between a clean inside corner and half a window
growing out of a wall.

**And a hair proud of the wall, rather than out past the sill.**  Standing off the wall at all is what
makes a wall built flat against the next wing count as buried; asked on the wall itself it would be a
coin toss.  But standing off by the whole depth of the sill asks about a spot the window does not
reach, and passes exactly the window whose glass is buried and whose sill just clears the wing next
door.

The test is a **plan view** and says nothing about height: a wing swallows whatever stands in it,
whether or not it is tall enough to.  That is the conservative way round — a window left out is a bare
wall, a window left in is a window looking into masonry.

`gallery/Local/towns/the-house-that-grew.igl` is this working: a house of five wings, with the
comparison spelled out in its own comments — break the plan into five plans of one wing each and the
half windows come back, sliced open and hanging in the join.

The **door** is taken as written rather than measured.  A door is a decision about how a building is
entered, and a plan that asks for one in a buried wall is better answered with a door in a strange
place than with a house that silently has no way in.

##### Why wings, and not any outline you like

Given any outline, the walls are easy: an [extrusion](advanced-surfaces.md#extrusion) of the
plan, with a second run nested inside it, is a wall of real thickness and costs nothing to write.

It is the **roof** that is hard.  A pitched roof over an arbitrary polygon means computing its
straight skeleton, which is a real algorithm and an unforgiving one.  Two gabled wings crossing need
none of it: the union of their two prisms **is** the valley, exactly and for free.  And since a
building that turns a corner is built as wings and drawn as wings, nothing is given up by saying so.

#### Vehicles

```
import 'vehicles' { Car, Van, Truck }

object Car(4.4)
object Van(5.6, 'winter')      { translate X 9 }
object Truck(8.5, 'summer', 3) { translate X -11 }
```

| | |
| --- | --- |
| `Car` | A saloon: rounded body, a glasshouse under a painted roof, four wheels in cut arches. |
| `Van` | A cab with a box behind it, taller than it is wide, and higher off the ground. |
| `Truck` | A cab and a flat bed with a load on it, on six wheels. |

**The first number is a length, not a height.**  That is how a vehicle is described — a car is four and a
half meters long, not one and a half tall — and everything else here that goes somewhere is described the
same way: the [vessels](#vessels), the [trains](#trains), the [aircraft](#aircraft), the
[spacecraft](#spacecraft) and the [Enterprise](#star-trek) all take a length first too.  The other two
numbers mean what they always mean, and only the length is required.

**These face `+X`**, so a vehicle drives to the right in a camera looking the usual way, and a street
running left to right needs no turning at all.  `rotate Y 180` sends one the other way.

**The season lays snow on whatever is flat and facing up** — roof, bonnet, boot, the top of a van's box
— and does nothing else.  A street whose houses are white-roofed while its cars are not is a street
that has quietly stopped making sense.

##### What makes a shape into something built

The buildings and the vehicles were both made of as few surfaces as would carry the shape, and shape
was never quite the problem: what they lacked was the small stuff that **projects or recesses**.  That
distinction is the whole of this pass.  A detail painted flat onto a wall does nothing at the angles a
street is actually seen from; a detail that stands out a hand's width catches the light on one side and
throws a shadow on the other, and it is those two edges that say a thing was *built* rather than
molded.

On a house that meant a **chimney** tall enough to stand clear of the ridge with a cap slab on it
(there was one before, whose top cleared the roof by a tenth of its height and read as a wart), a
**ridge cap** along the join of the two slopes, a **gutter** under each eave with a **downpipe** to the
ground, and a **doorway** rather than a door: a surround up both sides, a head across the top, and a
step at the foot.  The downpipe is the cheapest of them and possibly the most valuable — one vertical
line on a face otherwise made of horizontal courses, and the eye finds it at any distance.

On a vehicle it meant **wing mirrors** above all.  Everything else on a car lies flush or recessed —
lamps, plates, a grille all color the face without changing its outline — and a mirror is the one
thing that breaks the line of the body.  A body with an unbroken line reads as a pressed-metal toy
however well it is painted.  Then a **grille** with bars in a sunken recess, since a nose of paint and
two lamps reads as blank, **number plates**, and an **exhaust** off center at the back, because they
never come out of the middle.

##### What makes a box into a car

The same question [the buildings](#buildings) ask, with a different answer:

**Rounded edges, and this one is not optional.**  A shape with corners never reads as a vehicle, at any
size, from any angle.  Every body panel here is a
[superellipsoid](surfaces.md#superellipsoid) held down at about a fifth — a box with its edges taken
off.  This alone does more than the other three together.

**Wheels cut into arches, not bolted to a flat side.**  The arches are cylinders taken out of the body
with a `difference`, so a wheel stands in a hole rather than against a wall.  A wheel touching a flat
slab is a toy, and no amount of tire detail repairs it.

**The glass must be capped with paint.**  A glasshouse whose top is glass reads as a suitcase left on
the roof.  What turns it into a cabin is a painted roof panel a shade *wider* than the glass, so the
glass is only ever seen as a band beneath it.

**Gloss.**  A building is matte and a vehicle is not, and the highlight sliding along a wing is most of
what says *painted metal*.  Drop these to a building's `specular 0.05` and the shape stops reading long
before the color does.

**The clear coat and the glass follow [Fresnel](materials.md#fresnel).**  Lacquer gives back about five
percent of what meets it square-on and far more at a graze, so a roof seen from above shows its paint and a
flank seen along the street carries the sky.  Glass does the same from four percent: dark looked into,
bright looked across.  The [trains](#trains), [aircraft](#aircraft), [vessels](#vessels) and
[windows and doors](#windows-and-doors) are finished the same way, and their bare and brushed metals —
satin steel, alloy, foil — are real [metals](materials.md#metals), [rough](materials.md#roughness), so what
they mirror is blurred.

**Four of the six paints are metallic**, as most cars are — blue, green, sand and gray: flakes of metal in
the paint, a rough metallic mirror under a [clear coat](materials.md#a-clear-coat), and the flakes
[glint](materials.md#glints), so a wing in the sun sparkles near and has a smooth metallic sheen far off.
Red and white are solid paints, which have no flakes.  The snow a vehicle carries in winter glints too, as
every library's snow does: grains of ice a millimeter across.

#### Vessels

```
import 'vessels' { Sailboat, Trawler, Submarine }

object Sailboat(10)
object Trawler(22)   { translate Z 30 }
object Submarine(70) { translate Z -60 }
```

| | |
| --- | --- |
| `Sailboat` | A sloop: hull, fin keel, coachroof, mast and two sails. |
| `Trawler` | A working boat: hull, bulwarks, wheelhouse and a derrick. |
| `Submarine` | A teardrop hull, a sail, diving planes and a rudder. |
| `CarrierEnterprise` | USS Enterprise (CVN-65) as she was in 2004, her air wing parked on her deck; see [The carrier Enterprise](#the-carrier-enterprise). |
| `CarrierEnterpriseWake` | A sea with her wake in it. |
| `VesselWhite`, `VesselBlue`, `VesselGreen` | Topsides paint. |
| `VesselAntifoul` | What a hull is below the waterline. |

**The first number is a length**, as it is for the [vehicles](#vehicles) and for the same reason: a boat
is a thirty-footer or a sixty-meter trawler, never so many meters tall.  These are in **meters** and
they **face `+X`**, like the vehicles and the [trains](#trains).

There is no season, and the second number is **which one of that kind**, which for a `Sailboat` or a
`Trawler` is the paint on its topsides: white, blue or green (`0`, `1`, `2`).  A `Submarine` takes a
variant too and does nothing with it — it is the one dark steel whatever is asked — so that a call written
for one vessel serves for any of them.

##### The waterline is `y = 0`, and that is the whole of the convention

Every other library here stands its pieces on the ground: a chair's feet are at nought, a building's
footings are at nought.  A vessel has no such face.  What it has instead is a **waterline** — the level
it floats at — and that is what sits at nought, so a boat dropped at the origin floats correctly on a
[`Water`](#water) surface laid at the origin, with no draft to look up and subtract.

The consequence is that **a good deal of each of these is below `y = 0`**, which is the opposite of
everything else in these libraries.  It is worth knowing before you wonder why a vessel on a plane at
nought is buried to its deck.  It is not buried.  That is where the water goes.

##### What makes a solid into a hull

A hull is the one shape these libraries had not tried, and none of the obvious surfaces is it.

**A superellipsoid cannot do it**, which is a surprise, because it is what every road vehicle here is
made of.  Its `east` exponent shapes the waterline plane, and pushing that above one to get a pointed
bow pinches the *sides* in at the same time, because the exponent cannot tell the ends from the middle.
What comes out is a four-pointed star, full at forty-five degrees and hollow amidships, which is the
opposite of a hull in every particular.

**Two ellipsoids crossing are.**  Take two long ellipsoids, push them apart sideways, and keep only what
both contain: the overlap is a lens, pointed where they cross at the ends and fullest where they are
furthest apart amidships.  That is a hull's waterline plan exactly, and how far apart they sit is how
full the ends are — one number doing the job a table of offsets does in a real drawing.  A third
ellipsoid lying fore and aft gives the keel its rocker; a box takes the deck off level and cuts the
transom.  Four surfaces and one intersection is a hull.

**The bulwarks are the same hull cut twice.**  A hull stopped level at the deck is a launch; what you
stand behind in a sea is a wall carried up all round, and its plan has to follow the hull's own curve
rather than being a box set on top.  Taking a slightly smaller copy of the hull out of a slightly taller
one leaves a ring of exactly the right shape without any of it being drawn twice.

##### A sail bellies, which is why it is a patch

Three flat triangles will draw a sloop's rig and from a mile off they are honest enough.  But a sail
is the one part of a boat that is only ever the shape the wind is making, and a flat one reads as
card — so each is a bicubic [`patch`](surfaces.md#patch) with its four interior control points pushed
to leeward.  The twelve on the edges stay where the corners put them, so the luff still runs straight
up the mast and the foot still lies along the boom while the middle bags out between them.

**Its head is a short edge rather than a point.**  A patch is a quadrilateral by nature, so the
obvious way to get a triangle is to put all four control points of the top row on the masthead.  A
real mainsail does not come to a point either — it ends in a headboard a foot or so across, which is
what the halyard pulls on — and giving the top row that width keeps the patch a genuine quadrilateral
rather than a degenerate one.

These were flat triangles for a while, because a bellied patch rendered with pinholes of sky through
the cloth.  That turned out to be the patch's own dicing and not anything the sail was doing; see
[the patch](surfaces.md#patch) for what it was and what fixed it.

##### A submarine is far thinner than it looks in a photograph

Seventy meters by fifteen across is an airship.  A boat that length is about seven wide — a tenth of its
length, not a quarter — and the first attempt here used 0.115 of the length as the *radius* and came out
as a blimp.  It is also three shapes and not one: a single ellipsoid stretched to length has its
greatest girth exactly amidships and tapers from there to both ends, which is a fish.  A real boat has a
parallel middle body with a blunt bow on one end and a long fine run to the screw on the other, so it is
a cylinder between two unequal ellipsoids, each sized to meet the cylinder at full girth so the joins do
not show as rings.

##### The carrier Enterprise

```
import 'vessels' { CarrierEnterprise, CarrierEnterpriseWake }
import 'water' { Water }

object Water(400000, 400000, 'breezy') { material CarrierEnterpriseWake() }
object CarrierEnterprise()
```

USS Enterprise (CVN-65), the first nuclear carrier, as she was in 2004 — after the refit of 1979–82 had taken the
SCANFAR cube off her island and put rotating radars on a mast in its place: 342.3 m on her flight deck, 78.4 m
across it, 40.5 m in the beam at her waterline, drawing 12 m, her flight deck 19 m over the water.  She is a
particular ship rather than a length, so she takes no length; like the rest here she faces `+X`, her waterline
at nought and her middle at the origin, with her port side to `+Z`.

`CarrierEnterprise(planes)` parks Carrier Air Wing One on her deck as she carried it in June 2004 — Hornets
and Tomcats in two rows angled across her bow with their tails over her sides, Prowlers, Vikings and Hawkeyes
along her starboard edge either side of her island and a second rank inboard of them, two Seahawks on her
fantail and a Hornet on her port elevator, her landing area clear — from the [aircraft](#aircraft).
`planes` is `1` unless said; `0` leaves her deck bare.

No plans of her are public.  Her deck is drawn from a Navy photograph taken from straight overhead in November
2003, scaled to her published length and breadth; her hull, island and mast are from Navy photographs of her
underway in 2003 and 2004 from her bow, either beam and astern.  Her island has her number on both sides, the
Battle E to port, two decks of windows and her domes; her flight deck its landing area, its four catapults
and its elevators painted on.

**What makes a carrier read as one from the air is her edges.**  Her flight deck stands out over her hull by
up to twenty meters, and what lies under it — the sloping skirts carrying it, the hangar bays open under her
elevators, the catwalks and banks of life rafts round the rim — is the dark, busy band that frames the deck.
Drawn as a slab on a hull she was a model.

**Her wake is in the sea, not on it.**  `CarrierEnterpriseWake(along, across, turn)` is a sea water with her
wake in it — the white water her bow throws up and spreads down her sides, the churned band astern as wide as
her transom fading over several of her lengths, and the diverging Kelvin crests breaking white near her —
for the surface of water she stands in.  It is a pattern in her frame, so it lies where she lies: give it the
place and turn she was given, `along` and `across` for her `translate` in X and Z and `turn` for her
`rotate Y`.  Foam laid as decals on a second sheet of water over the first read as stickers and doubled the
render; read from the place, it costs nothing to say.

From a helicopter off her bow her side foam, fifteen meters wide amidships, foreshortens to a few pixels, and
what shows white is her bow wave and her wake — as it does in photographs of her.  From that height the
`water` library's five wave trains also beat into a quilted pattern the open ocean does not have:
[`the-enterprise-underway.igl`](../gallery/Local/showcase/the-enterprise-underway.igl) writes its own sea, seven
trains of unrelated lengths and headings.

#### Sailing Ships

```
import 'sailing-ships' { SchoonerEnterprise, PolaccaTripoli, GunSmoke }

object SchoonerEnterprise(-28) { rotate X -7 }
object PolaccaTripoli(-25)     { rotate X -4  translate [24, 0, -30] }
object GunSmoke(28, 34, 17)    { rotate Y 180  translate Z -3.4 }
```

| | |
| --- | --- |
| `SchoonerEnterprise` | The United States schooner *Enterprise* as she was in 1801: a twelve-gun topsail schooner, built at Baltimore in 1799. |
| `PolaccaTripoli` | The Tripolitan corsair *Tripoli* as *Enterprise* left her on 1 August 1801: fourteen guns, her mizzen shot away and her side holed. |
| `GunSmoke` | The bank of white powder smoke a broadside leaves, drifting downwind off a ship's side. |

**Each of these is one particular ship**, not a kind of one: the [vessels](#vessels) are the ones to reach
for when a harbor wants filling.  They are in **meters**, they **face `+X`** and they float with their
**waterline at `y = 0`**, as the vessels do, so a ship dropped at the origin floats on a
[`Water`](#water) surface laid there.  `+Z` is her port side.

**The first number is her trim**: how far, in degrees, her booms and yards are swung off her centerline.
Positive swings them to port, which is where they go with the wind on her starboard side; negative, to
starboard.  Her sails belly to the same side, her headsails are sheeted to it and her colors stream that
way, so one number says where the wind is.  The second, `belly`, is how full her sails are drawn: one is a
working breeze, nought hangs them flat.  **She stands upright**: a ship sailing heels to leeward, and how
far is the scene's to say, with a `rotate X` (negative heels her to starboard).

**Neither ship's plans survive.**  *Enterprise*'s dimensions are her builder's: 84 ft 7 in on deck, 60 ft on
the keel, 22 ft 6 in in the beam, drawing 9 ft 6 in aft.  Her lines are the Baltimore schooners' of her
day, sharp, low and dragged deep aft, lofted from sixteen stations; her rig, her paint and her ports are
Antoine Roux's portrait of her, drawn from life in 1806 (the Naval History and Heritage Command's NH 54388):
both masts raked twelve degrees, a fore yard and a topsail yard on the foremast, gaffs on both, the main
boom reaching four meters past her taffrail; black topsides with an ochre band her ports are cut in. She
carries six guns a side, as she did in 1801 (Roux drew her after a rebuilding with seven), her crew at her
starboard guns, marines in her shrouds, and the fifteen-star ensign of 1795 at her main peak.

*Tripoli* is drawn as the Barbary polaccas were: about *Enterprise*'s size, with a long beak, a sheer rising to a
high stern and fore and main masts each **one spar**, square-rigged to the truck, which is what made a
polacca.  She flies the Karamanli flag, green with three white crescents, and her crew in red caps crowds her
larboard side.  The accounts disagree on whether she had two masts or three; she has three, since what
they agree on is that *Enterprise* shot her mizzen away, and it lies over her starboard side with its
lateen yard and sail.

##### The paint and the planks follow the sheer

A ship's paint runs along her sheer, the curve her rail makes from stem to stern; a gradient up a hull is
level, and a level band on a curved rail runs off it at both ends.  So the band is a
[decal](materials.md#decals), its outline drawn along the sheer in the side view and projected across her.
Below the waterline she is coppered, and that is a level line, so it is a blend by height; the two are one
material on her hull, the decals in the blend's paint.

Her planks follow the sheer too.  Each ship is planked by a [`planks`](pigments-and-patterns.md#planks)
roughening [warped](pigments-and-patterns.md#warp) so its strakes run with her rail and close in toward her
ends, which her paint fills but does not hide; her bulwarks are planked along her deck line, her deck laid in
boards each its own shade with pitch between them, and her spars and fittings grained.

##### Smoke

`GunSmoke(long, reach, high)` is a box `long` meters along a ship's side, reaching `reach` downwind and
`high` up, filled with a scattering [medium](scene-files.md#scattering): thick at the muzzles along its near
edge, rising and spreading as it drifts, broken into billows by three scales of noise.  It is built with
the muzzles along `X` at `z = 0` and drifting toward `+Z`, so turn it to put `+Z` downwind and stand it at
the ship's side.  `variant` gives another billowing, and `thick` (0.25) how dense it is.  Black powder burns
to a **white** smoke, nearly all of whose light is scattered rather than stopped, so this is lit by the sun
and the sky as a cloud is, and a scene with it in wants `medium samples` above the sixteen it gets unless
told, or it shows as grain.

[`gallery/Local/showcase/the-enterprise-and-the-tripoli.igl`](../gallery/Local/showcase/the-enterprise-and-the-tripoli.igl)
is the action itself, both ships and both broadsides' smoke.

#### Water

```
import 'water' { Water, SeaWater }

object Water(700, 900, 'breezy') { material SeaWater  translate Z 300 }
```

| | |
| --- | --- |
| `Water` | A body of water lying in X/Z with its rest level at `y = 0`, centered on the origin. |
| `SeaWater` | Deep water: dark, blue-green, mostly a mirror. |
| `LakeWater` | Fresh water over a bed near enough to see, letting more through. |
| `PoolWater` | Clear water in a tiled pool, almost entirely a window. |
| `WaterCrest(state)` | How far the water of a state can rise above its rest level: what to add to `y` to stand something on it rather than in it. |

**The surface comes without a material, and you must give it one.**  What a body of water looks like is
mostly its material, so shipping the surface with one would be shipping the half that matters least.
This is the same bargain [the skies](#daylight) strike: take both halves or the picture disagrees with
itself.

The states run `glassy`, `calm`, `breezy`, `choppy`, `rough`.  Each sets two things — how steep the
swell is and how far apart the crests run, which between them say how tall it stands.  **The crests get longer as
well as taller**, which is what makes a rough sea read as *large*: waves that grow taller without
growing longer look like a scale model of themselves.

`Water(across, along, state, variant)` takes its extent in X and Z.  **Make it larger than the picture
needs.**  Enlarging costs almost nothing — an ocean reaching the horizon measured 1.5 seconds against
1.4 for a pond, because a ray finds the surface just as quickly either way — while a box cut too small
ends in a straight edge in mid-water, which reads as a cliff.  `variant` shifts every wave train's
phase, so two bodies of water in one scene are not the same water twice.

##### What makes a surface into water

**The waves are really there.**  This is a [`swells`](surfaces.md#swells) surface, so the silhouette
against the horizon is as rough as the middle of the picture, the shadows are wave-shaped, and what the
water refracts is bent by the slope it actually has.  A
[`normal` block](materials.md#roughening-the-surface) on a flat plane gets a similar look head-on for
far less work, and gives itself away at exactly the place a seascape is looking: at the horizon a flat
plane is still a straight line.

**The shape is water's own, and it is no longer tuned.**  Each piece of water travels in a *circle* as
a wave passes, so it bunches up under a crest and spreads out under a trough.  The crests draw up and
the troughs flatten out because of that, and the crests lean into the direction they travel for the
same reason — one cause, not three effects to be dialed in separately.

This library used to say all three by hand: a `crest` for height, a `sharpness` that raised a rectified
sine to a power, and a `lean` that sheared the field sideways by its own height.  Each had to be found
by eye, and the sharpening had a flaw that could not be tuned out — **a number near nought raised to a
power is much nearer nought over a broad stretch**, so sharpening a crest necessarily flattened the
trough with it, and at `rough` the troughs came out as dead-flat leaf-shaped patches that read as a
fault in the renderer.  Mixing two thirds sharpened with one third plain held that at bay.  None of it
is needed now.

**One number says how rough the water is**: `steepness`, the height of a wave against how far apart its
crests are.  Real waves break at about 0.45; a trochoid closes to a cusp at 1.0, steeper than the sea
ever gets.  The five trains a body of water carries are set from it, falling from the swell's own
steepness to under a third of it — a real sea is closer to *equally* steep at every scale, and the
first attempt here let the ripples fall away as fast as their length, which left a sea of bare rolling
swell far smoother than the sine water it replaced.

**The budget is what tells this apart from a sum of sines.**  The trains must add to less than one, or
the water would fold over itself and there would no longer be a single height at a place.  The sine
water this replaces added to **1.068** — steeper than water can actually be, which a sine allows only
because it has no breaking point to run into.  These add to 0.775 at their roughest, and no further:
the surface gets dearer to draw the nearer the total comes to one, since what it prunes with loosens
as `1 / (1 - steepness)`.

**It is faster than the sines were**, which is not what anyone would guess of a surface that has to
solve for its own shape.  A field written as a sum of sines is bounded by walking its expression tree;
a surface that knows what it is can say where the water could possibly reach in closed form.  The same
scene at 400×300:

| state | as sines | as swells |
|---|---|---|
| `glassy` | 1.48s | **0.70s** |
| `calm` | 2.24s | **1.08s** |
| `breezy` | 2.79s | **1.47s** |
| `choppy` | 3.83s | **2.18s** |
| `rough` | 3.89s | **3.07s** |

**It still wants anti-aliasing, and that is the bill for the waves being real.**  Real detail at a
distance aliases.  At one sample a pixel, water going away from the camera turns to gray mush near the
horizon, because each pixel is averaging some normals that mirror the sky and some that look down into
the dark, and the average of those is neither.  On the `choppy` scene above at `-a adaptive:3`: **93
seconds against 2.18**.  That multiple is worse than the sine water's, because a truer crest is sharper
and gives the sampler more to find — but the wall-clock is better all the same, since the same setting
cost the sines **135 seconds**.

**Give it something to reflect.**  Water is mostly a mirror, and a mirror in an empty room shows an
empty room — a flat background color makes water look like paint whatever else is right about it.  A
gradient will do; one of [the skies](#daylight) does it better.

**What this still will not do.**  A wave that actually *breaks* — a crest folding over into a tube — is
past where this can go.  Turning the shape round to ask what stands at a place needs there to be one
answer, and past a steepness of one there is more than one.  The cusp at 1.0 is the nearest it comes.

#### Rigging

```
import 'rigging' { MooringBollard, MooringLine, AnchorChain, RopeBarrier, TelegraphLine }

object MooringBollard(0.6) { translate [2, 0, 0] }
object MooringLine([-2, 1.2, -1], [2, 0, 0], 0.6, 0.3)
object AnchorChain([-2, 1.6, 1], [1, 0, 3], 0.4)
object RopeBarrier([-4, 0, 4], [4, 0, 4], 4)
object TelegraphLine([-30, 0, 15], [30, 0, 15], 4)
```

Rope, wire and chain, and the things they are made fast to.

| | |
| --- | --- |
| `Mooring` | A laid rope hung between two places: manila, nylon, polypropylene or steel wire rope. |
| `MooringLine` | A mooring line from a place on a boat to a `MooringBollard`: an eye dropped over the bollard, the line hung from its splice. |
| `AnchorChain` | Galvanized short-link chain hung between two places, its links sized for an anchor. |
| `MooringBollard` | A cast-iron bollard on a quay, waisted under a broad head that keeps a rope from riding off. |
| `Cleat` | A horn cleat: a bar with two horns on two legs, for a rope to be made fast round.  Its length runs along X. |
| `RopeBarrier` | Cast-iron stanchions along a line, a rope hung in a swag between each two through the rings on top. |
| `TelegraphLine` | Wooden poles along a line, each with a crossarm and porcelain insulators, the wires hung from pole to pole. |

**What hangs is a [catenary](advanced-surfaces.md#catenary)**, said by how far its middle sags below the
straight line between its ends.  So each of these takes where it hangs from and to, then the sag:
`Mooring` and `AnchorChain` between any two places, `MooringLine` from a place on a boat to where a
bollard stands, and the barrier and the telegraph line from post to post along the ground between two
places, the posts set evenly along it.  A rope that runs some other way — round a bollard, along a deck
— is a [`rope`](advanced-surfaces.md#rope) along a spline of your own, in one of the library's
materials: `RiggingManila`, `RiggingNylon`, `RiggingPolypropylene` and `RiggingGalvanized`.

**A mooring line is made fast by an eye.**  `MooringLine` takes the place on the boat, where the bollard
stands and how tall it is (as its `MooringBollard` was given), then the sag, the kind of rope and how
thick it is.  It lays an eye spliced in the line's end over the bollard's head and round its waist, its
two legs closing at the splice toward the boat, and hangs the line from the splice to the boat.

**A kind of rope is said by name**: `'manila'` unless said, `'nylon'`, `'polypropylene'`, or `'wire'`,
which is laid from six strands where fiber rope is laid from three.  A telegraph line's wires are
[strands](advanced-surfaces.md#strand) of metal, so from any distance they are faint whole lines
rather than rows of dots.

**Everything is in meters**, as a rope is the size a rope is: a mooring line 24 mm across unless said,
an anchor chain's links 9 cm long, a bollard 0.6 m tall, telegraph poles 7.5 m.
`gallery/Local/marine/a-trawler-at-the-quay.igl` moors a trawler alongside a granite quay with all of
them.

#### Cloth

```
import 'cloth' { Flag, Canvas }

object Flag(1.8, 1.1, 'wind') { material Canvas  translate [0, 1.6, 0] }
```

| | |
| --- | --- |
| `Flag` | Held along its left edge, free at the other three, folds growing outward. |
| `Banner` | Held along its top edge and hanging; also what to reach for for a curtain. |
| `Sheet` | A loose horizontal cloth: a sheet, the top of a tablecloth, a tarpaulin. |
| `SheetRise` | How high a `Sheet`'s ripples stand, for putting something down on top of one. |
| `Canvas` | Heavy cotton duck, almost entirely matte. |
| `Silk` | Light enough to see a little light through, with a sheen. |
| `Cotton` | Plain sheeting, matte and pale — for when the cloth is not the subject. |

The states run `still`, `breeze`, `wind`, `gale`, and each sets three things: how deep the folds are,
how many of them there are, and how far they lean as they cross the cloth. **The lean is what stops
it reading as corrugated iron** — folds that run straight and parallel are what a roofing sheet does,
not what cloth does.

**How deep the folds go is a fraction of the cloth's short side, not a distance.** That is what lets a
hand flag and a stadium banner both look right without being told which they are; waves that grow
deeper without growing longer look like a scale model of themselves, which is the same trap
[water](#water) sets.

Each takes its size in scene units, then a state and a `variant`. The variant moves the folds along,
so two flags flying on the same day are not the same flag twice.

**Each is built where it is held**, so nothing has to be lined up by hand: a `Flag`'s held edge runs
up the Y axis from the origin with the cloth reaching along +X, so a mast is a cylinder at the origin
and nothing else; a `Banner` hangs from the origin along +X, so a beam to hang it from is where you
put it.

**A `Sheet`'s lowest point is at `y = 0`, not its middle**, so it is laid on a table by translating it
to the table's top and nothing more. A ripple written the obvious way swings equally either side of
nought, and half of a cloth laid that way is *inside* whatever it is lying on — which shows as the
table coming through the cloth in patches. `SheetRise(across, along, state)` gives how high the
ripples reach above that, for standing something on the cloth.

##### What makes a surface into cloth

**The folds are really there.** Each of these is a [`parametric`](advanced-surfaces.md#parametric)
surface, so the wave is in the geometry: the edge against the sky undulates, the shadow it throws is
fold-shaped, and a light behind it falls on the folds it actually has. A
[`normal` block](materials.md#roughening-the-surface) on a flat rectangle gets a similar look head-on
and gives itself away at the silhouette, which is where the eye goes first.

**Cloth is lit from both sides, and that is worth having rather than working around.** These surfaces
enclose nothing, so a sun behind a flag lights the face you are looking at. That is what thin fabric
does, and it is most of what separates a flag from a painted sheet of metal.

**What is not here is cloth that knows what it is lying on.** A tablecloth draped over a table takes
its shape from the table, and nothing here looks at the scene around it. `Sheet` will sit on a flat
top convincingly; a cloth falling over the *edge* of something, or caught on a corner, is not a wave
and this library does not pretend otherwise.

#### Fur

```
import 'fur' { ShagRug, Wool }

object ShagRug(60, 40, Wool)
```

Fur, fleece and pile you can name.  [Hair](advanced-surfaces.md#hair) grows on any surface from a few
numbers, and nobody knows which numbers make a shag rug; everybody knows what one looks like.

| | |
| --- | --- |
| `ShagRug` | Long, loose pile, two inches of it, curling and lying every which way.  Its length and width, then a finish. |
| `PlushRug` | Short, dense, upright pile, cut level.  Its length and width, then a finish. |
| `Sheepskin` | A hide the shape of the sheep it came from, its long fleece falling in curling locks.  Its length, then a finish. |
| `TeddyBear` | A teddy bear sitting up, facing -Z.  His height, then his `coat` and `muzzle`. |
| `Wool`, `Mohair`, `Fleece` | Pale fibers, from nearly matte wool to mohair that shines. |
| `Straw`, `Moss`, `Bristle`, `Plush` | Thatch, a mossy cushion, a brush, a soft toy. |
| `FurBlack`, `FurBrown`, `FurTawny`, `FurRed`, `FurCream`, `FurWhite`, `FurGray` | Natural fur, colored by its melanin. |

**Everything is in inches**, as the [furniture](#furniture) is, so a rug goes beside a sofa at the size
on its label, and a scene in meters scales both by the same `Inch = 0.0254`.  A finish carries no size,
and dresses hair of any length.

**A finish is the hair's own material**, for a hair block's `material`, and its `roughness` is how
blurred the strands' highlights are.  The rugs and the sheepskin are made of their finish as well, as a
rug's backing is woven of its yarn: pale pile passes much of the light falling on it down to whatever it
grows from, which sends back only as much as its color says, so pale pile on a dark backing comes out
gray.

**The teddy bear's fur takes its color from what he is made of**, so a bear of another color is two
materials: `coat` for most of him and `muzzle` for his muzzle and the pads of his paws.  Keep them matte —
`specular 0` — since fur shows its skin between the strands, and a glossy skin shines through like a
plastic toy under a fuzz.

**Strands here are thicker than real ones, and fewer.**  A real rug has a hundred fibers where these have
one; drawn that fine there would be millions to a rug, each showing as no more than the share of a pixel
it covers.  Fewer, thicker strands of the same color lying the same way look the same for a small part
of the cost — a rug is about a hundred and fifty thousand of them.

#### Outdoor Lights

```
import 'outdoor-lights' { StreetLamp, WallLantern, BollardLight }

object StreetLamp(5)                    // dark
object StreetLamp(5, 'summer', 2, 1)    // burning
```

| | |
| --- | --- |
| `StreetLamp` | A column with a lantern on it: a period one, or a modern cobra head. |
| `WallLantern` | A lantern on a bracket, for the wall of a building. |
| `BollardLight` | A knee-high post with a lit band, for a path or a forecourt. |

The first three numbers mean what they mean everywhere — **how tall**, **what time of year**, and **which
one of that kind** — except that a `WallLantern` takes the season and does nothing with it: winter caps a
`StreetLamp`'s lantern and a `BollardLight`'s top with snow, and leaves the wall lantern as it is.  The
season is there so that a scene handing every fitting the same three numbers can hand them to this one
too.  There is a fourth here, and it is the interesting one.

##### `lit` is off by default, and that is arithmetic

A lamp lights a scene the way [`fire`](#fire)'s flames do: an emissive `medium` inside a shell, marked
`gives light`.  That is the honest way to do it, because the thing you can see and the thing doing the
lighting are then the same object and cannot disagree.

It is also **eleven times the cost of a point light** — one lamp took 2.49 million scene rays against a
point light's 218 thousand on the same scene, and four lamps took 9.65 million.  It scales with how many
are *burning*.  Most scenes with street lamps in them are daylight scenes where the lamps are off, and
those should pay nothing, so an unlit lamp is only geometry.

##### Brightness is free; smoothness is not

Two knobs, and it is worth knowing which does what, because guessing gets it backwards.

**Density is the brightness, and it costs nothing.**  Measured on the ground under a five-meter lamp:

| density | ground (of 255) | render time |
| --- | --- | --- |
| ×2,000 | 61.6 | 12.5s |
| ×10,000 | 128.1 | 12.1s |
| ×50,000 | 244.3 | 12.0s |

There is no ceiling — it climbs until the ground blows out — and the time does not move, because density
is a number in a function.  The numbers therefore get large and look alarming, and large numbers are
free.  The library ships ×6000, which lights a house front across a pavement rather than just a pool of
ground under the column.

**The light is linear in that number; what you see is not.**  This is worth keeping straight, because the
table above looks like a square root and this section used to say it was one.  A volume light delivers
emission times the amount of emitting stuff over the inverse square, and the amount of stuff *is* the
density — there is no square root in it.  What bends the curve is the picture's
[output curve](context.md#gamma): unless a scene says `no gamma`, light is encoded for the screen by the
sRGB curve, which over most of its range is close to a 1/2.2 power — 0.45, near enough a square root to
pass for one — and the brightest of it is eased further by the [film curve](context.md#film-curve).

Measured over four doublings of the density, on the same scene rendered both ways (under the plain 2.2
power that was the output curve when this was written; the sRGB curve bends it much the same way):

| | exponent |
| --- | --- |
| `no gamma` | 0.75 → 0.86 → 0.92 → **0.93**, converging on 1 |
| corrected (the default) | 0.38 → 0.40 → 0.42 → **0.43**, converging on 1/2.2 |

So for an ordinary corrected picture the rule of thumb is sound — five times the number buys about twice
the light.  Just do not carry it into a scene that has turned gamma off, where the number does exactly
what it says.

**`samples` is not a second brightness knob.**  Tripling it from 24 to 72 moved that same measurement
from 61.6 to 59.1 — nothing, within the noise it exists to reduce — and tripled the render time.  It buys
smoothness; only density buys light.

##### Why these glow rather than carry a light

A fitting could carry a real light now: a `group` may hold [lights of its own](lights.md#lights-on-things),
set out wherever the group is placed, and `indoor-lights`' `Anglepoise` does exactly that, a glowing
filament that lights nothing and a spotlight in the head doing the real work.  These street fittings stay
emissive because the thing you see glowing and the thing doing the lighting are then one object and cannot
disagree, and because a lamp at the end of a street is seen as much as it lights.  A scene that wants a
hard-edged key light from one is free to put a light in it.

One consequence worth expecting: an emissive globe is an **area** source, so its shadows are soft.  That
is more truthful than a point light's hard edge, and it does mean a lamp-lit scene looks gentler than a
studio one.

##### Turn the ambient down, and check what it was worth

Every material carries an `ambient` — the fraction of its own color it shows with no light on it, standing
in for bounced light the renderer does not trace.  In a daylight scene that is a small, sensible fudge.  In
a scene lit by these lamps it is competing with the thing you built, so a night scene should say so:

```
context { scale ambient by 0 }
```

That reaches every material at once, including the ones a library named for itself, which a scene has no
other way to touch — see [The Context Block](context.md#ambient).

Then measure what it was actually worth, because the guess is usually wrong.  In
`gallery/Local/towns/a-street-after-dark.igl` the answer is: almost nothing.  Of what lights the house
fronts, the lamps are about 98%, the sky light about 2%, and every material's own ambient a little over
half of one percent.  The reading that sent me looking was the opposite of that, and it came of removing
the sky light and finding the picture got *brighter* — which it does, but for an unrelated reason.  A scene
with no sky light in it gives every material that never mentions ambient 0.1 rather than 0, and that flip
gains more than losing the sky costs.  Change one thing at a time.

##### A lantern has to be mostly glass

The period `StreetLamp` was a single tapered `lathe` first, which is a handsome shape and completely
opaque — the globe sat inside it and the light had nowhere to go, so a *lit* lamp rendered as a dark blob
on a pole.  It is now a base, a cap and four corner posts, with the glass left as the gap between them.
The same trap waits for any fitting built as a solid of revolution.

And an unlit fitting needs pale glass, not dark.  A globe left dark reads as a hole in the lamp, which is
the commonest way an unlit fixture goes wrong.

##### The white lamp is a glow, and sodium is not

The modern white lamp glows at 5000 K, which on the default daylight balance is a faintly warm white.
The sodium lamp stays a color, and for a reason: sodium does not glow because it is hot.  It gives off
light at one narrow yellow line, so no temperature describes it, and naming one would light the street
with the wrong kind of light in a [spectral](context.md#spectral-light) render.

#### Street Furniture

```
import 'street-furniture' { Bench, LitterBin, Bollard, Railing, PostBox, BusShelter, CycleStand }

object Bench(1.8)                { translate [0, 0, 5] }
object LitterBin(1.0, 'winter')  { translate [3, 0, 5] }
object Railing(9.0)              { translate [0, 0, 3.6] }
```

| | |
| --- | --- |
| `Bench` | Slatted seat on cast ends, for a pavement or a park. |
| `LitterBin` | A bin on a post, or a tapered drum on the ground. |
| `Bollard` | A short post that stops a car and not a person. |
| `Railing` | A run of pedestrian guard rail, posts and bars. |
| `PostBox` | A pillar box, or a smaller wall-mounted one. |
| `BusShelter` | A roof, three glazed sides and a bench under it. |
| `CycleStand` | A hoop to lean a bicycle against. |

The first number is a **length** for the things that run along a pavement — `Bench`, `Railing`,
`BusShelter` — and a **height** for the things that stand on it.  The two after it are the usual pair,
what time of year and which one of that kind.

This is what goes on a pavement after [`roads`](#roads) has built one and [`outdoor-lights`](#outdoor-lights)
has lit it, and it is the difference between a street that has been modeled and one that looks lived in.

##### Everything with a front faces `-Z`

A bench, a shelter and a post box all have fronts, and they point the way a
[window](#windows-and-doors) does.  So the *far* pavement of a street running along X is the cheap side
to furnish — everything faces the road, and the camera, with no rotation — while the near pavement wants
`rotate Y 180` on every piece.  A bollard, a bin and a cycle stand have no front and do not care.

##### Scale a lathe across and up separately

A turned shape — a bin, a bollard, a pillar box — is a `lathe` whose path is drawn to a radius of one and
whatever height it needs.  Scaling that **uniformly** ties the thing's width to its height, and street
furniture is exactly the family where that is wrong: a bin, a bollard and a post are each about the same
width whatever height you ask for.  A meter-tall bin scaled uniformly came out **840 across**, which is a
water butt, and a bollard came out **780**, which is a stump.  Real ones are about 450 and 200.

```
scale [height * 0.225, height * 0.424, height * 0.225]
```

##### An aperture has to be a hole

A litter bin's opening and a post box's slot are cut with a `difference` against a box rather than
painted on with a darker pigment.  A dark rectangle on the front of a red drum reads as a *label*; a hole
reads as a slot, because it has an edge that catches the light on one side and not the other.  It costs
one subtraction on a shape that is a dozen segments to begin with.

##### What a shelter's glass number actually decides

`StreetGlass` is 0.74 through, slightly green and slightly reflective.  It is worth saying what that
number is *not* for, because the obvious guess is wrong and this section first said it: a clearer panel
does **not** render as a hole.  Measured against a dark object standing behind the shelter, the panel
reads 39.7 at 0.74 and 48.1 at 0.95, and stripping its specular and its reflection as well only reaches
50.4 — against 90.1 for the open sky beside it.  `filter` goes on tinting whatever crosses the glass, so
the panel stays visible however clear you make it.

What the number decides is **how much a shelter dims what is behind it**, which is a composition choice.
0.74 is a panel you read the street through rather than one you look past.

##### Snow settles on the horizontal and nowhere else

`'winter'` puts a cap on a bench's slats, a bin's lid, the flat of a bollard, the crown of a pillar box
and the top of a wall box, a railing's top rail, and a shelter's roof.  The `CycleStand` gets none, and
deliberately: it is a round tube 70 across, which in life holds a line of snow about a pencil wide, and
modeling that is a lot of geometry to put where nobody will look.  Getting this wrong in either
direction — snow down the sides of a bollard, or a shelter roof left bare — is what makes a snowy render
look dusted with icing sugar rather than snowed on.

#### Indoor Lights

```
import 'indoor-lights' { TableLamp, FloorLamp, Pendant, Sconce, Anglepoise }

object TableLamp(0.55)                        // lit, unlike a street lamp
object FloorLamp(1.65, 2)  { translate X 2 }
object Pendant(0.85)       { translate Y 2.6 }
object Anglepoise([0.3, 0.76, 0.2])           // a desk lamp, reaching over to light that place
```

| | |
| --- | --- |
| `TableLamp` | A base with a shade on it, for a table or a sideboard. |
| `FloorLamp` | The same light on a stem, standing on the floor. |
| `Pendant` | A shade or an opal globe on a flex, hanging from the ceiling. |
| `Sconce` | A bowl against a wall, throwing its light up it. |
| `Anglepoise` | A sprung desk lamp on two arms, reaching over and turning its head to light a place. |

The first number is a size and the second is which one of that kind — but there is **no season**, so
`variant` is the *second* number here where the outdoor fittings take it third.  Nothing indoors knows
what month it is, and a parameter that never means anything is worse than one that is missing.

`Anglepoise` is the exception, and its first number is **the place it is to light**, with its height over
that place after it.  Stood where it is put, the lamp turns its turret to face the place, reaches with its two
arms — thirty centimeters each, from pivot to pivot — until its head hangs that height over it, and turns its
head at the wrist to look at it; the spotlight is in the head, so the pool of light lands there.  A place out of
reach finds the arms straight out toward it, and the elbow will not bend further than a real one does.  The
springs at the foot are stretched between the turret and the lower arm.  These are
[joints](animation.md#joints), so a lamp handed a place that moves follows it: `a-lamp-at-work` in the gallery
moves only the place, from a book to a pad and back.  Its variant is the enamel (0 red, 1 black, 2 cream), and
it is lit differently from the others: by a tungsten spotlight in the head, with a small glowing filament that
lights nothing, rather than by the shared bulb, so it costs what a spotlight does.

##### `lit` is on by default, which is the opposite of outdoors

[`outdoor-lights`](#outdoor-lights) ships its lamps dark because most scenes with a street lamp in them
are daylight scenes where the lamp is off and should cost nothing.  Indoors that runs backwards: a room
is a room because something in it is lit, and an interior with every fitting dark is not a scene of a
room at night, it is a scene of nothing at all.

It costs the same eleven times a point light, and it still scales with how many are burning, so light a
room with one or two and leave the rest as dark glass.

##### A bulb is a bulb, whatever it is screwed into

Every fitting here uses the **same** bulb — one radius, written down once — rather than one scaled to
its own size, and that is not tidiness.  What a volume light delivers goes as the *volume* of the
emitting stuff, so a bulb sized as a fraction of its fitting makes a floor lamp several times a table
lamp and a pendant several times again, from the very same density.  The first cut of this library did
exactly that, and the pendant and the sconce blew out while the table lamp sat at a third of them.

The compensation is exact, if you ever need it: hold `density × radius³` constant and the light
delivered does not move.  Measured on a wall with the three pairings ×52,000 at 0.030, ×15,400 at 0.045
and ×6,500 at 0.060, it read 22.2, 21.8 and 21.7.

##### The shade is the whole difficulty, and it is not what you would guess

A lantern's problem is that it must be mostly *glass* — build one as a solid of revolution and the globe
sits inside something opaque, lighting nothing.  A lampshade is that problem asking for the opposite
answer, because a shade is *supposed* to block the light sideways.  It is open top and bottom, and what
a table lamp really does is throw two cones, one at the ceiling and one at the table.

So a shade here is a real open-ended `conic` with a translucent material.  `transparency` is how much
crosses it and `interior { filter }` is what color that comes out, and a shadow ray obeys both.
Measured on a wall beside a lamp, it is exactly linear: 0.07, 0.18 and 0.40 gave 1.95, 4.95 and 10.92,
while the wall *above* held at 64.2 throughout — the up-cone leaves by the open top and does not care
what the linen does.

**What `transparency` does not do is make the shade glow**, which is the obvious guess and is wrong.
Set the linen to 0.001 — opaque in all but name — and the shade still reads 220 of 255.  An open surface
is lit from *either* side here, so the bulb inside lights the shade and what you see from outside is
that shading, not the bulb through it.  That is a gift rather than a nuisance: the glow costs nothing
and is not a knob, so `transparency` can be chosen purely for how much light should reach the room.

The same fact is why a `Pendant`'s opal globe works at all.  A globe *encloses* its bulb, so every ray
out of it crosses the glass; it lights the room because opal is translucent and a shadow ray is dimmed
rather than stopped.  Build the same globe out of anything opaque and the fitting goes dark.

##### A ring around a shade has to be narrower than the shade

The floor lamp wore a gallery ring at its waist, at `height * 0.105`, where the shade measures about
0.135 across — so it hooped straight out through the linen and rendered as a bright wire laid across
the middle of the lamp.  It is a finial on top now.  Anything wrapped around a tapered surface has to be
measured against that surface *at that height*, not against the widest part of it.

##### The bulbs glow at 2800 K, so balance the camera for them

Every fitting's bulb is a [glow](lights.md#color-temperature) at a tungsten filament's real
temperature, 2800 K, or 5800 K for the cool variant.  The variants run in fours: 0 is brass under linen,
1 steel under linen and 2 bronze under a dark shade, each with a tungsten bulb, and 3 is steel under linen
with the cool one — so a fitting left at its default is warm, and a daylight-colored lamp is asked for as
variant 3.  A filament really is that orange: left on the
default balance, which is daylight's, a room lit by these comes out deeply orange, the way a photograph
taken on daylight film does.  What a room looks like to someone standing in it is a camera balanced
for its bulbs:

```
context { white balance 3300 }
```

A little above the bulbs' own temperature, so the room stays warm rather than turning neutral.  It is
what `gallery/Local/interiors/a-room-after-dark.igl` does.  A cool-variant fitting in that room comes
out distinctly blue, as a daylight-colored lamp in a tungsten-lit room really does.

#### Windows and Doors

```
import 'windows' { Sash, Casement, Shutters }
import 'doors'   { Door, GlazedDoor, DoubleDoor, Fanlight }

object Sash(0.30, 0.46, 0.14)  { translate [-1.9, 1.05, -0.14] }
object Door(0.28, 0.62, 0.14)  { translate [0, 0.64, -0.14] }
```

| | |
| --- | --- |
| `Sash` | Two sashes stacked, with a meeting rail across and glazing bars up each. |
| `Casement` | Side-hung leaves either side of a mullion, with a transom near the head. |
| `Shutters` | A pair of louvered leaves, to flank a window that is already there. |
| `Door` | A paneled leaf, with a surround up both sides, a head across and a step at the foot. |
| `GlazedDoor` | The same, with the upper panels replaced by glass and a bar across it. |
| `DoubleDoor` | Two leaves meeting on a center stile. |
| `Fanlight` | A light over a doorway, to sit above one already there. |

**These are placed with their middle on the face of the wall**, so a wall built as a cube scaled
`[wide, tall, deep]` takes an opening at `translate [across, up, -deep]` and needs no arithmetic beyond
that.  **All three numbers are half-sizes**, matching that cube — which is not the convention the rest of
these libraries use, and is this way because every part of an opening is placed relative to a wall built
the same way.

After the three sizes come the usual two, **what time of year** and **which one of that kind**.  Winter
lays snow on a window's sill and a door's step.  The variant picks the paint: a window's frame is white,
cream or green (`0`, `1`, `2`), a door's leaf black, red, blue or green (`0` to `3`).  `Shutters` and
`Fanlight` take both and do nothing with either — the shutters are always the one green and the fanlight
is glass in a stone surround — so that a wall handing its season and variant to every opening in it can
hand them to these as well.

**A sash or a casement can be broken.**  Each takes a last number, how many of its panes are smashed: a
sash has twelve, a casement three, and which ones go is set by the variant — `Sash(0.30, 0.46, 0.14,
'summer', 1, 3)` has three panes out of twelve broken.  Each is a [fracture](advanced-surfaces.md#fracture)
of its pane, struck at a point of its own and shattered round a hole in rings and spokes, each shard
turned a degree or two so it catches the light its own way — which is how a broken pane is seen at all,
since glass this dark is black in its cracks either way — and the dark of the room behind shows through
the hole rather than the wall the glass is set in.  Nought, or left off, and the window is whole, and
exactly the window it always was.

**[`buildings`](#buildings) imports both of them**, which is what these libraries are chiefly for: a
`House` and a `Tower` now differ in their *openings* as well as their proportions, and a scene can put the
same sash into a wall it built itself.  That was impossible until recently — a library could not import
another, and the choice was between a copy of every window inside `buildings` and a house that could not
have one.

##### The depths have to stack in order

This is the whole difficulty of an opening, and it went wrong in both directions before it came right.

`-Z` is outward, so the wall's face is `z = 0` and **anything at positive Z is buried inside the wall**.
Working outward from there:

| | span | |
| --- | --- | --- |
| glass | −0.30d … +0.20d | deepest, seen through the opening |
| glazing bars | −0.68d … −0.32d | recessed in the reveal, in front of the glass |
| frame, panels | −0.72d … −0.52d | on the face |
| surround, sill | −1.0d … +1.0d | standing proud of everything |

Put the glass in front of the bars and it hides every one of them — a sash renders as a single blank
sheet.  Put it at positive Z instead and the wall hides the glass, so the window renders as an empty hole.
Both of those look like the geometry is missing rather than misplaced, which is what makes them hard to
diagnose from the picture alone.

**And a glazed door needs a hole, not merely fewer panels.**  Leaving the upper panels off changes
nothing, because the leaf is a solid slab standing in front of wherever the glass goes: the door comes
out looking exactly like a paneled one with a plain top half.  It takes a `difference` to make a real
opening, and the reveal that leaves is what makes the glass read as set *into* the door.

##### What makes a hole in a wall into a window

The [buildings](#buildings) library says an opening needs glass set back, a frame standing proud, and a
sill that overhangs and throws a shadow.  All of that still holds.  What these libraries add is the
fourth thing, which only matters once a camera comes close:

**An opening is divided.**  A single sheet of glass reads as a shop window at best and a mirror at worst;
a flat door leaf reads as a painted rectangle.  What says *window* is the bars across it, and what says
*door* is a raised panel — because a pane and a panel are each about a fixed size in the world, so how
many of them there are tells the eye how big the wall behind them is.  A wall with one enormous pane has
no size at all.

#### Roads

```
import 'roads' { Road, Curb, Pavement }

object Road(80, 7)
object Curb(80)        { translate Z 3.5 }
object Pavement(80, 3) { translate Z 5.2 }
```

| | |
| --- | --- |
| `Road` | A carriageway: cambered, worn where the wheels run, with a line down the middle. |
| `Curb` | A curb run, for the edge of a carriageway. |
| `Pavement` | A footway in slabs, for behind the curb. |
| `CrazyPaving` | A garden path of flagstones of every shape, laid in mortar. |
| `Junction` | The mouth where a side road opens off a main one. |
| `CurbCorner` | A quarter circle of curb, for the corner where two roads meet. |
| `Crossing` | A zebra, laid on a carriageway of the same width. |
| `Crossroads` | Where two roads cross, with a stop line across each side arm. |
| `Roundabout` | An island with a carriageway round it. |
| `CurbArc` | A curb along part of a circle, for where a ring has to be broken. |
| `CurbRing` | A whole circle of curb, for a roundabout's island. |
| `ParkingLot` | A rectangle of asphalt with bays marked on it. |

**The first two numbers are a length and a width**, because a road is the one thing in these libraries
that genuinely has two sizes and no sensible ratio between them — though a `Curb` has only the length,
and the curved curbs take a radius instead (a ring which way it faces as well, and an arc where it starts
and how far it sweeps besides).  The two after them mean what they always mean, **what time of year**
and **which one of that kind**; a `Crossing` takes only the season.

**These run along `X`**, like the [vehicles](#vehicles) and the [trains](#trains).

**The road surface is `y = 0`** and everything else hangs below it, which is exactly where `vehicles`
puts the bottom of its tires — so a car dropped on a road at the same origin stands on it.  It does mean
a `plane` at `y = 0` is the wrong ground for a street: put the verge a little lower, around `-0.12`, and
let the curb stand out of it.

The variant picks the surface, and here that is a bigger choice than a color: `0` is new asphalt, nearly
black; `1` is worn asphalt, grayed and cracked; `2` is concrete, pale and laid in bays.  A `Curb` and a
`Pavement` take a variant and do nothing with it — curb stone is curb stone and a slab is a slab, whatever
the carriageway beside them is laid in — and so do `CurbArc`, `CurbCorner` and `CurbRing`, which hand
theirs on to `Curb`.  It is there so that a street can hand the same season and variant to every piece
of it.

**`CrazyPaving` is the exception to both**: a garden path rather than a street, it lies on the ground at
`y = 0` with its top five centimeters up, and its variant only lays its stones afresh.  It is a slab
broken flat by a [fracture](advanced-surfaces.md#fracture), every joint running straight down to the
mortar the stones are laid in, each stone worn at its edges, set a shade off level and in a grain of its
own, in buff, gray and a warmer stone with some rose in it.  After rain it is wet; in winter snow lies
along its edges, where nobody walks.

The season is `'summer'` or `'winter'`, which lays snow along the crown and banks it in the channels — or
**`'wet'`, the street after rain**.  `'wet'` is this library's alone: the others take a season they do not
know as their own default, so a rainy scene gives the road pieces `'wet'` and everything else the season
the rain fell in.

```
object Road(70, 7, 'wet', 1)
object Curb(70, 'wet', 1)          { translate Z 3.5 }
object Pavement(70, 3.2, 'wet', 1) { translate Z 5.3 }
```

##### After rain

**A wet road is a darker road under a film of water.**  The water soaks into the surface and darkens it —
wet asphalt returns little more than half the light dry asphalt does — and lies on top as a sheet that
mirrors what is above it, by [Fresnel](materials.md#fresnel): two percent square-on, as water always does,
and nearly all of it at a graze.  So a wet street seen along its length is bright with sky and lamps, and
one seen from above is merely dark.

**The film is not a mirror everywhere.**  Over open asphalt it is thin and follows the grain, so what it
mirrors is [blurred](materials.md#roughness); in the wheel tracks, polished smooth and worn a little
hollow, it pools and the reflection comes back nearly sharp; in the channels it is a stream.  So a wet road
shows its tracks as two long bright streaks and its channels as ribbons, which is what a road after rain
actually looks like.

**It is dear.**  Every wet surface but the curb is rough, so it looks in `reflection samples` directions
at every point, and at night each of those lands on something the lamps light.
`gallery/Local/towns/a-street-after-rain.igl` sets `reflection samples 8` in its context, which halves the
cost, and with the sampler is still plenty for reflections already blurred into streaks.

##### What makes a slab into a road

A road is the flattest thing in any of these scenes, so it has the least to work with.

**Camber.**  A road is crowned so water runs off it, by about one part in forty — far too little to see
directly, and most of what stops a carriageway reading as a sheet of paper, because the crown catches
light differently from the channels.

**Wheel tracks.**  Traffic polishes two bands in each lane and leaves the crown, the lane middles and the
channels matte.  This is the strongest cue that a road is *used*, and it wants to be a **small**
difference over a wide band: giving the tracks three times the surround's specular reads as two stripes
painted down the road.

**Dirt at the edges.**  Nothing sweeps the last half meter against a curb.  A road the same color from
edge to edge reads as newly laid whatever its surface says.

**Asphalt is much darker than it looks.**  New asphalt returns about a twentieth of the light falling on
it, which is darker than almost anyone mixes it — and the [rocks](#rocks) lesson applies exactly.

##### The surface is `parallelogram`s, and that is not a saving

This is the part worth reading if you are going to build anything long and thin.

A pattern is [worked out in the surface's own space](pigments-and-patterns.md#patterns-live-in-the-surfaces-space).
A strip of carriageway built as a cube scaled `[30, 0.06, 0.25]` therefore stretches its granite thirty
times along the road and squashes it to a quarter across — the first version of this rendered long
longitudinal streaks and not one crack anywhere.  A [`parallelogram`](surfaces.md#parallelogram) is given
a corner and two edge vectors and carries **no transform at all**, so its pattern is in world
coordinates.  That also makes the cracks run continuously across the strip seams, which compensating a
cube's scale would not.

**Each strip is tilted rather than laid flat.**  A parallelogram takes edge *vectors*, so giving the
second one a `Y` component puts the strip on the camber's slope and lets consecutive strips meet exactly.
Flat strips leave a vertical step at every seam and neither way of hiding one works: butting them shows
the dark build-up through the step, and overlapping them by a centimeter turns the higher edge into a lip
that casts a thin shadow down the road.

**A joint is a gap, not a line laid on top.**  Concrete is laid in bays, so the wearing course is laid in
bays with a gap between them and the build-up shows through.  A dark cube across the road cannot do it —
a cube is flat and the road is crowned, so it sits *under* the surface across most of the width and pokes
out only near the channels.  Asphalt gets one bay the length of the road and a gap of nothing, so the
same loop serves both.

##### Cracks are the rare end of `crackle`, and where that end is matters twice

`crackle` climbs from nought at its seed points towards the cell walls, so darkening only near the top
paints the walls and leaves a sparse net of lines over an even surface.  Spread the same map evenly over
nought to one and the whole road becomes dark crazy paving.  But the top is lower and narrower than it
looks, and this went wrong in both directions before it came right:

- Measured over sixty thousand points, crackle's 95th percentile is **0.508** and its 99th is **0.666**.
  Dark tones at 0.68 and 0.82 are therefore *past the end of the distribution*, and rendered a road with
  no cracks in it at all.
- Moved to 0.56, they picked out only crackle's **vertices**, where three cells meet, and rendered as
  scattered dots.  Whole walls need a wider band: 0.46 is about the 91st percentile.
- And the cells have to be small.  The top few percent of crackle is a *ring* around every wall, so at
  55 cm cells those rings render as dark blobs; only at 20 cm do they read as cracking.

##### Joining two roads

**A junction is a piece of main road, not a shape of its own.**  The main road's camber runs straight
through it and the side road ramps up to meet it, which is what a real side turning does — the
alternative is to invent a surface draining both ways at once, and then neither road's channel lines up
with it.  So `Junction` is the same carriageway with the markings left off, because markings stop at a
junction, and a scene lays road either side of it:

```
object Road(30, 7)     { translate X -19 }
object Junction(7, 8)
object Road(30, 7)     { translate X  19 }
```

**`CurbCorner`'s origin is its center of curvature, not the corner.**  This is the one thing here that is
easy to get wrong.  For a pavement corner at `(cx, cz)` with road on its `+X` and `+Z` sides, the center
sits a radius *diagonally inside* the pavement at `(cx - r, cz - r)`, and the arc meets the straight runs
at `(cx - r, cz)` and `(cx, cz - r)` — so those runs stop a radius short of the corner.  Put the origin on
the corner itself and the arc swings away into the pavement, leaving a gap at both ends.

Two straight curbs mitered at a right angle look like a drawing; a radius looks like a street.  It is a
loop of short straight `Curb` runs turned around the arc, and the turn that points each face outward is
`-90 - a`: a `Curb` runs along X with its face looking towards `-Z`, and under `rotate Y θ` that face
lands on `(-sin θ, 0, -cos θ)`, which equals the outward normal `(cos a, 0, sin a)` exactly there.

**A crossing's bars run along the road, not across it**, which surprises people who have not looked
lately — you walk across a zebra *between* its stripes.  That turns out to be the geometry the
carriageway is already built from, so a bar is one strip of it painted, and picks up the camber for free
by being tilted exactly as the strip beneath it.

##### Crossings of two roads, and roundabouts

`Crossroads` is a `Junction` with two arms instead of one, and adds the thing that makes a crossing of
two roads read as a junction rather than as a hole where the markings stop: a **stop line** across each
side arm.  Its deck reaches a corner radius past the side road on each side, so there is carriageway under
the four rounded corners.

Those corners have to be written out rather than looped, and it is worth saying why, because a loop is the
obvious thing to reach for.  For a main road of width `w` crossing a side road of width `v` with radius
`r`, the four centers are at `(±(v/2 + r), ±(w/2 + r))` — and unless the two roads happen to be the same
width those are *not* symmetric under a quarter turn, so rotating one placement by ninety degrees does not
land on the next.

`Roundabout` is the island plus the circulating carriageway.  The carriageway is `disc`s, which is the same
trick the straight road plays with `parallelogram`s: a disc takes a center, a normal and a radius, and an
`inner radius` makes it an annulus — so it carries no transform and its pattern is in world coordinates
rather than stretched round the ring.  Three concentric annuli give the worn band where traffic actually
circulates, and since they are flat and share their radii exactly they abut with no seam at all.

**It is flat, and that is deliberate.**  A real roundabout has a crossfall and there is no honest way to
put one here: a disc is planar by definition, and stacking concentric rings at descending heights brings
back exactly the vertical-step seams the straight road had to be tilted to avoid — and a disc, unlike a
parallelogram, cannot be tilted without becoming an ellipse.  A crossfall over six meters is fifteen
centimeters, which is worth less than a ring of dark seams.

**There is no curb round the outside of it**, because a roundabout's outer curb is broken at every entry
and a full ring lays curb straight across each approach, walling the roads off.  Teaching the primitive
about arms would mean telling it how many, how wide and at what angles, and it would still be wrong for
the roundabout whose arms are not evenly spaced.  So the scene lays `CurbArc`s between its own entries,
the same division of labor `Junction` uses:

```
object Roundabout(4.5, 6)
for arm in [0, 3] {
    object CurbArc(10.5, 21 + arm * 90, 48, 1)
}
```

`CurbArc`'s `facing` is `0` for a face pointing away from the center — an island, with the road outside —
and `1` for a face pointing towards it, with the road inside.  `CurbCorner` is this over ninety degrees
and `CurbRing` over the whole circle, and both are *calls* to it rather than second copies of the loop:
they started as copies, drifted immediately, and a test that renders a corner against a ninety-degree arc
and compares them pixel for pixel caught it on its first run.

One more thing about arcs.  **The segment count goes as the square root of the radius, not the radius.**
The gap a chord leaves is `r · (1 − cos(turn/2))`, so holding that fixed makes the segment angle scale as
one over root `r`.  A rule linear in the radius over-segments a big arc and under-segments a small one —
and the small one is where it shows, since a tight corner is what a camera gets close to.  At four
segments per unit of radius a four-and-a-half meter island came out visibly polygonal: twenty-degree
segments bulge nearly seven centimeters off the circle, which is half a curb's width.

##### Parking

`ParkingLot(width, depth)` is a rectangle of asphalt with two rows of bays against its long edges and an
aisle between them.  Bays are 2.5 m wide and 5 m deep, which is what a bay is, and the count comes from
the width rather than the other way about — so a lot is whatever size the scene needs and the bays divide
it evenly.

One thing to watch: the bay depth is `depth * 0.42` up to a limit of five meters, so a **shallow lot gets
shallow bays** and a car parked in one hangs out the back of it.  Nine meters deep gives 3.8 m bays, which
a 4.4 m car overhangs by more than half a meter; fourteen gives the full five.

##### Winter on a road is not winter on a roof

**The traffic clears the tracks and nothing clears the rest.**  So snow lies along the crown, where no
wheel runs, and banks up in the channels where it is thrown.  A road under snow with a clean unbroken
white surface is a road nobody has driven since it fell.

#### Trains

```
import 'trains' { Locomotive, Tender, Track }

object Track(60)
object Locomotive(11.6)
object Tender(8.05) { translate X -10.35 }
```

| | |
| --- | --- |
| `Locomotive` | A Great Western 4-6-0: coned boiler, copper-capped chimney, three coupled drivers on rods. |
| `Tender` | The six-wheeled tender that runs behind it, coal heaped above the coping. |
| `Track` | A length of line: rails on sleepers on ballast, at standard gauge. |
| `TrackAlong` | The same line laid along a [spline](animation.md#along-a-spline), round whatever curves it is drawn with. |

**The first number is a length**, as it is for the road [vehicles](#vehicles) and for the same reason —
an engine is described by how long it is, not how tall.  For `Track` it is how much line you want, and
`TrackAlong` takes the spline to lay it along instead.  The other two numbers mean what they mean
everywhere, **what time of year** and **which one of that kind**, but only the season does anything here.
There is one engine and one tender, so `Locomotive` and `Tender` take a variant and ignore it: it is
there so that a call reads like any other library's, and so that the distance run, which comes after it,
is always the fourth number.  `Track` and `TrackAlong` take a season and nothing after it, and ignore that
too — a line in winter is drawn as bare as one in summer.

**These face `+X`**, like the road vehicles, so an engine runs to the right in a camera looking the usual
way and a line laid left to right needs no turning — and so an engine put [`along`](animation.md#along-a-spline)
a spline runs the way the spline does.  On a curve, give it a `wheelbase`, so that it rides on its end axles
with both on the rails, and put the tender at the engine's distance less the length between their middles:

```
import 'trains' { Locomotive, Tender, TrackAlong }

Bend = spline {
    move to -20, 0, -20
    line to 0, 0, -20
    curve 11.05, 0, -20, 20, 0, -11.05 to 20, 0, 0
}

object TrackAlong(Bend)
object Locomotive(11.6) { along Bend by 20  wheelbase 7 }
object Tender(8.05)     { along Bend by 20 - 10.35  wheelbase 4.5 }
```

The rails and the ballast are sweeps of their own cross-sections along the spline, and the sleepers are
spaced evenly along it, so that a loop's last meets its first with no gap.  `a-model-railway` in the
gallery runs a train round an oval of it.

**The last number is how far it has run**, nought unless said, and it is what sets an engine in motion.
Every wheel is a [`joint`](animation.md#joints) turned by that distance over its own radius, the crank pins
turn with the drivers they stand in, the crosshead slides to wherever the main rod's length puts it, and the
rods are [`span`s](animation.md#marks-and-spans) between marks on what they join — so the rods rise, fall and
swing because the pins went round.  Hand it the distance its `along … by` is handed and the wheels roll rather
than slide:

```
object Locomotive(11.6, 'summer', 1, Run) { along Bend by Run  wheelbase 7 }
object Tender(8.05, 'summer', 1, Run - 10.35) { along Bend by Run - 10.35  wheelbase 4.5 }
```

The distance is a number by the time the engine has it, so the wheels are taken at the frame's instant rather
than blurred through it.  Keep a train slow enough that a wheel turns less than half a spoke a frame, or the
spokes seem to stand or run backward, as they do on film: the bogie's twelve spokes on wheels of 0.457 m allow
3.6 meters a second at thirty frames a second.  `an-engine-under-way` in the gallery is shot from a camera car
keeping pace, at 2.8.

**Rail top is `y = 0`.**  Everything the engine is made of is measured up from the rail it stands on, and
the sleepers and ballast hang below.  An engine and a length of track therefore drop into a scene at the
same origin and simply fit — but it means a `plane` at `y = 0` is the wrong floor for a railway.  Put the
ground a little lower, around `-0.64`, and let the bed stand out of it.

What it is a model of is 5972 *Olton Hall* in the crimson she was painted for the films, with the
nameplates she wears there.  The dimensions are the prototype's, to the nearest fraction that matters:
six-foot drivers, a coupled wheelbase of fifteen feet six, standard gauge, thirteen feet from rail to
chimney top.  They are written in **meters**, by the same trick the [brick](#buildings) uses with inches
— one line fixes how long a meter is for this engine and everything after it is a real measurement, so
changing the length keeps the proportions without turning every number into a fraction of a fraction.

##### What makes a box into a locomotive

Five things, and the first two are worth more than the rest together.

**Spokes.**  A locomotive wheel is mostly air, and a solid disc reads as a toy at any size.  The rim is a
`difference` of two cylinders and the spokes are a `for` loop of thin bars turned about the axis, twenty
to a driver.  What that buys is not only the wheel: it is the striped *shadow*, and the daylight coming
through the frames under the boiler.

**Rods.**  Spoked wheels alone still read as a cart.  What says *engine* is the coupling rod tying all
three drivers together and the main rod reaching back from the cylinder, because those are the only parts
whose whole purpose is that the thing moves.  They are [`tube`s](advanced-surfaces.md#tube) of their true
length, flattened along one axis, since a rod is forged flat and a round one reads as plumbing, and each is
spanned between the marks it joins, so it goes wherever they have gone.

**A boiler that tapers.**  This is the Great Western signature and it is nearly free: one
[`lathe`](advanced-surfaces.md#lathe) turns the barrel as a single revolved profile.  A parallel boiler is
a tube; a coned one is a locomotive.  It has to be the *paint* that is turned, though — sleeving a
straight crimson cylinder over a tapered lathe throws the taper away and leaves a sausage.

**No dome.**  Almost every other engine has a steam dome standing on the barrel and a Great Western taper
boiler does not, because the regulator is in the smokebox.  Leaving it off only works if it is deliberate:
the boiler top runs clean from the chimney to the safety valve, and that clean line is most of what makes
the class recognizable.

**Copper and brass, in two places only.**  The chimney cap and the safety valve bonnet.  Everything else
bright on the engine is lining, and lining is thin.  Put polish anywhere else and it stops looking like a
locomotive and starts looking like a fairground ride.

##### The bed is the railway

At any distance a railway *is* two bright threads on a dark bed, and the bed is worth as much care as the
engine standing on it.

**A rail is two colors.**  The head is wiped bright by every wheel that passes and the web below it rusts.
Painted one color the whole line vanishes into the ballast it sits on.

**The ballast is one extruded trapezoid**, wide at the bottom and narrower at the top, with each top corner
taken off by a `quad`.  It began as two flattened cubes stacked one on the other, which gives a stepped
profile no heap of stones has.  Its top sits far enough below the sleeper tops to leave them about half
proud — at a tenth proud, which is where it started, the bed reads as a slab with planks laid on it rather
than as stone packed around them.

**Gravel wants a pattern with cells in it**, not a noise, and which way round to map it is the whole
question.  [`crackle`](pigments-and-patterns.md#continuous-patterns) is nought at its seed points and
climbs towards the cell walls, so the seeds are the middles of the stones and the walls are the gaps
between them.  Mapped dark-to-light in the obvious direction that paints the *gaps* pale, and a bed of
crushed rock comes out as a white net drawn over dark ground — a mosaic, not gravel.  It wants the other
way about: pale at nought where a stone face catches the light, dark at the top where the shadows are.

And the stops are percentiles, not an even spread.  Measured over sixty thousand points, crackle runs 0 to
1 but its median is **0.158** and only a hundredth of it is above **0.666**, so an even map leaves
practically the whole bed in its darkest two tones.  This is the same trap the [rocks](#rocks) fell into,
and the reason to measure a pattern before mapping it.

##### Winter on an engine is not winter on a house

The season had to be thought about here rather than copied.  **A boiler in steam is hot**, so nothing lies
on the barrel, the smokebox or the chimney.  What carries snow is everything the fire never reaches: the
buffer beam, the front platform, the cab roof and the tender.  An engine caught in snow with a white
boiler is an engine nobody has lit, which is a different picture from the one a winter scene wants.

#### Chess

```
import 'chess' { Pawn, Rook, Knight, Bishop, Queen, King, Board, ChessAt, Ivory, Ebony }

object Board(8)
object King(1.0, Ivory) { translate [ChessAt(8, 4), 0, ChessAt(8, 0)] }
object Pawn(1.0, Ebony) { translate [ChessAt(8, 3), 0, ChessAt(8, 6)] }
```

| | |
| --- | --- |
| `Pawn` | A ball on a collar. |
| `Rook` | A tower, its battlements cut out of it afterwards. |
| `Knight` | The horse's head — the one piece that is not turned. |
| `Bishop` | A miter, with the slit cut in its face. |
| `Queen` | A coronet of points. |
| `King` | The tallest, carrying a cross. |
| `Board` | Squares, a border, and nothing else. |
| `ChessAt` | Where a square's middle is, along one axis. |

**The first number is the set's scale, not the piece's height.**  `King(1.0)` is a king one unit tall
and `Pawn(1.0)` is the pawn that belongs beside it — about half that.  Each piece carries its own
proportion, so a whole set is one number repeated and the men come out in the relation to each other
that a real set has.  Asking for each piece's own height instead would mean a scene had to know all
six ratios to lay out a board that looked right.  The proportions are a Staunton set's: taking the
king as 1, the queen is 0.83, the bishop 0.74, the rook 0.68, the knight 0.66 and the pawn 0.50.

**A square is 0.57 of a king, and `Board` is drawn at the scale the pieces are.**  So a set written
at `size 1.0` stands on `Board(8)` without either being scaled: the squares come out 0.57 across,
which keeps a rank of eight pawns from touching, and a king's 0.47 base has room in the middle of
one.  The board's top is at `y = 0`, so a piece translated onto a square needs no height worked out.

##### The color is an argument, and deliberately not a block on the call

Either would work:

```
object Pawn(1.0, Ebony)                  // this
object Pawn(1.0) { material { ... } }    // or this
```

and the difference is that the second one cannot be *shared*.  A call carrying its own material block
is built afresh every time, because the block is laid over whatever the call made; a material handed
in as an argument is part of what identifies the call, so the sixteen pawns of a game are built once
and stood in sixteen places.

**That is a claim about building and not about speed, and on a turned piece it buys nothing
measurable.**  Thirty-two pawns drawn both ways came out pixel for pixel identical and within the
noise of each other — 0.456, 0.476, 0.457 seconds against 0.498, 0.460, 0.442 — because a pawn is two
lathes and building one costs nothing worth saving.  Where it tells is the knight, which is a blob and
a swept mesh rather than a turning.

##### Every piece stands on the same foot, at its own size

The turned foot is one shape, drawn once at the size a king uses, and **scaled per piece rather than
used at one size**.  A real set does not give every man the same base: the smaller the piece the wider
its foot in proportion, because a pawn wants the same stability out of less height.  Taking base
diameter over height, a Staunton king is 0.47 and a pawn 0.68.  One foot at one size makes the king
look spindly or the pawn look bloated, depending which you drew it for.

##### The knight is the one that is not turned

Five of the six are outlines on a lathe, which is what a chessman is: a thing made by turning.  The
knight is a horse's head, and a head is not a solid of revolution.  It is a **blob** — the neck and
skull as overlapping spheres and cylinders whose fields add — with the ears turned separately and a
**sweep** laid along the crest for the mane.

Three shapes were tried for the head before the blob, and each failed for a reason worth knowing.
A **tube** cannot do it: a tube's radius is one number per station, so its face and jaw lines are
forced to mirror each other about the spine, and a horse's are nothing alike — the face is concave
where the jaw below it is convex and much deeper.  An **extrusion** cannot do it either: it carries
one flat outline straight through, so the piece reads as a slab with a rim however the silhouette is
drawn.  A blob is the shape that has neither constraint, because the fields simply add and the jaw
owes the top of the head nothing.

**The mane's spline is fixed geometry and scales bodily with the rest.**  It was measured off this
particular neck and this particular skull — the tube's back edge offset by its own radius, then the
blob's crest found by marching rays out from the head until the field crossed its threshold — so its
control points describe one horse.  That is the right answer for a chess piece, whose proportions
should not change with its size, but it means the head cannot be re-proportioned by changing a number.

#### Furniture

```
import 'furniture' {
    DiningTable, DiningChair, Armchair, Sofa, Bookcase, KitchenRun, Bed, FurnitureWalnut
}

object DiningTable(60)                       // five feet, and thirty inches to the top
object DiningTable(36, 36, FurnitureWalnut)  // a square one, in walnut
object DiningChair() { translate Z 26 }      // one to sit at it on, facing the table
object Armchair()                            // a chair is its own size
object Sofa(78)                              // and a sofa is six and a half feet of one
object Bookcase(36, 60)                      // three feet across, five up, and full of books
object KitchenRun(96, 2)                     // eight feet, with a sink in the third unit
object Bed(60)                               // a queen; 38 is a twin and 76 a king
```

| | |
| --- | --- |
| `DiningTable` | A table to eat at: top, apron and four legs. |
| `DiningChair` | One to sit at it on. |
| `LowTable` | The low one in front of a sofa. |
| `Sideboard` | A carcass on short legs, to stand against a wall. |
| `Armchair` | A seat, a back, two arms and four feet. |
| `Sofa` | The armchair, gone long, with cushions. |
| `Bookcase` | Sides, shelves, and as many books as fit. |
| `Desk` | A table to work at, with a pedestal of drawers under one end. |
| `KitchenRun` | A length of base cabinets under one continuous counter. |
| `WallCabinets` | The ones that hang over it. |
| `Range` | A cooker, flush with the counter. |
| `Refrigerator` | The tallest thing in a kitchen. |
| `Bed` | Frame, headboard, mattress, cover and two pillows. |
| `Wardrobe` | A tall carcass with two doors and a cornice. |
| `Dresser` | A chest of drawers. |
| `Nightstand` | The little one beside the bed. |
| `FurnitureStone` | A counter. |
| `FurnitureSteel` | What the appliances are. |
| `FurnitureOak` | The pale, open-grained wood most furniture in a room is. |
| `FurnitureWalnut` | Darker, for a piece meant to sit apart from the rest. |
| `FurnitureLinen` | What a chair is covered in. |

**It is written in inches.**  The [trains](#trains) are in meters and the [brick](#buildings) is in
inches, for the same reason both times: a thing with real dimensions should be written in the units it
is actually sold in, so the numbers can be checked against a tape measure rather than against each
other.  Furniture is sold in inches — a sixty-inch table, a seventy-two-inch sofa — so that is what
these take.  A room comes out a hundred and forty-four units across, which is twelve feet, and reads
as such.

**A piece stands on `y = 0` and grows upward**, so it drops onto a floor at the origin without a height
to work out, the same as the [street furniture](#street-furniture) does.

**The wood is finished in satin varnish**, [rough](materials.md#roughness) and following Fresnel, so a
tabletop seen across a room carries a soft sheen of the window and one seen from above shows its grain.
The steel is brushed, carrying a blurred picture of the room, and the stone counter is polished.  The
satin costs: a rough surface looks in sixteen directions, and a kitchen of wooden cabinets renders about
four times as slowly as it did with a plain highlight.  A draft can say `context { reflection samples 4 }`
to make it cheap and grainy.

##### The height does not follow the first number

Everywhere else in these libraries the first argument scales the whole thing.  Here it is the size of
the **top**, and the height is whatever that kind of furniture is.  A table twice as long is not twice
as tall — it is a table for more people, at the same thirty inches as every other table, because the
people are the same size.

Getting this wrong is what makes a rendered room feel like a doll's house without anyone being able to
say why.  The heights are the real ones and they are worth knowing, because they are not guesses: a
dining table and a desk are both **thirty inches**, a low table is **eighteen**, a sideboard is
**thirty-two**, and a chair seat is **seventeen**, which is the height of the back of a knee.

The one exception is the dining chair, whose seat is at **eighteen** — a chair you eat at is drawn up
to a thirty-inch table and a chair you sit back in is not.  An inch is the whole difference between
them and it is the right inch.  The bookcase is the other exception, and the opposite one: its height
*is* an argument, because a bookcase is the only thing in a room built to the wall it stands against
rather than to the person using it.

##### Scale the library into the scene, not the scene into the library

Every scene in the gallery that uses this library was written before it, in its own units — the chess
scene counts in kings, the lamp-lit room in meters, the candle scenes in units of five and a half
inches.  None of them was converted.  Each says what an inch is worth and scales the furniture by it:

```
Inch = 0.0254                                        // this scene counts in meters
object Sideboard(48, Oak) { scale Inch  translate [1.35, 0, 1.95] }
```

**That is the way round to do it, and not merely the lazy one.**  A scene's unit is load-bearing
wherever the scene has a number that is *per unit* — a light's `fade distance`, a medium's absorption
and scattering, a `medium samples` count walking a shade.  Converting a scene to suit a library
rescales all of those silently, and the picture that comes back is lit differently for no reason the
file admits to.  The candle scenes are the clear case: their whole subject is how far one flame's
light reaches, and `fade distance 0.7` means nothing once the units move under it.

##### A material handed in is read in the primitive's space

Each piece takes its material as an argument, for the reason [the chess men do](#chess): a call
carrying its own material *block* cannot be shared, and one handed a material as an argument can.

But there is a second thing about it, and it costs a render to find.  **A pattern in that material is
evaluated in the primitive's own space, not the scene's** — so a wood grain written to fall every 0.22
of a scene unit must be restated in inches before it is passed in, and its ring axis, which sat in the
desktop when the desktop was the plane `y = 0`, must be lifted to thirty where the desk's top actually
is.  Left alone the old numbers still render.  They just render a desk with almost no grain on it.

##### Which way the grain lies, and where its axis sits

A `wood` pattern is rings about an axis, so any face square to that axis shows them as circles — end
grain.  Furniture is cut with the grain along the length of a piece, so the rings want to run along
`X`, and **the axis is `Z` with the radius taken in `X`–`Y`, so turning them along `X` takes a
`rotate Y 90` and nothing else will do it.**  Stretching `X` instead — `scale [120, 0.5, 0.5]`, which
looks as though it ought to lie the rings down along `X` — only makes them enormously elongated
ellipses that are still about `Z`.  It is worth saying because the wrong version *renders*: it is
wood-colored, it has a hint of figure in it, and there is nothing in the picture that says it is not
wood.  Measured against the grain it replaced, it had 60% of its contrast.

**And the axis is lifted to `y = 26`, which is the one number in the library that is not a
dimension.**  Left on the origin it runs along the floor, and a tabletop is then twenty-nine inches off
it — so the surface crosses the rings almost tangentially and the grain arrives stretched into bands
inches apart, which reads as a stain rather than as wood.  Lifted to twenty-six the axis runs through
the pieces themselves: near the middle of a sideboard, just under a table's top.  That is where a
flat-sawn board's cathedral figure comes from — the arch a plank shows when the saw passed close to
the heart of the log — and it is the difference between a table that is brown and a table that is
wooden.

##### The chair is superellipsoids and everything else is cubes

A table really is made of boards with square arrises, so boxes are the honest shape for one.  Stuffing
has no sharp edge anywhere on it, and a chair drawn in cubes reads as a crate with a cushion on it
however well proportioned it is.  So the armchair's base, back and arms are `superellipsoid`s with
small exponents — 0.25 on the base and back, 0.38 on the arms, an arm being the roundest part of a
chair — while its feet stay cubes.

Two things go wrong on the way, and both are about what rounding takes away:

**Parts that abut must be made to overlap.**  Two cubes meeting face to face are joined; two
superellipsoids are not, because each curves away from the corner it shares.  An arm resting exactly on
the seat floats, with daylight under it.  The back and both arms reach three inches *below* the seat's
top face; only their tops are where the chair's outline needs them.

**The base is a block, not a slab on legs.**  Drawn as a thin seat floating between two arms, an
armchair reads as three separate boards and the eye looks straight through where the upholstery should
be.  A chair is a solid thing with a seat on top of it, and the feet only lift it off the floor.

##### A kitchen is a run, not a set of pieces

Everywhere else in this library a call gives you one thing you could carry.  `KitchenRun` gives you a
length of wall, because that is what a kitchen is sold and fitted as — and because a counter is the
one surface in a house that is deliberately continuous.  Units butt up under a single slab and the
joins are meant not to show.  Asking for cabinets one at a time and laying a counter over them is how
a kitchen is *built*, but it puts the scene author in the business of making the seams line up, and
the first seam that does not is the one thing in the render that says this is not a kitchen.

The standard heights are standard everywhere and worth not guessing at: a counter is **thirty-six
inches** and **twenty-four deep**, wall cabinets hang with their bottoms **eighteen inches above it**
— fifty-four off the floor — and are **twelve deep**, so you can stand at the counter without meeting
them.  A range sits flush at thirty-six.

`KitchenRun`'s second argument is which unit holds the sink, counting from the left from zero, or `-1`
for a run without one.  The counter is a `difference` either way: **a `group` holding an `if` is a
legal thing to subtract and an empty one subtracts nothing**, so the run does not need two spellings
of its counter for the two cases.  Note that only *surfaces* may stand inside an `if` — a material, a
transform or a name belongs to the group around it.

##### A metal shows nothing of its own

`FurnitureSteel` started out a light gray, which is roughly what stainless looks like to the eye.
Under a working light it went to white and took every edge on the appliance with it: the door lines,
the handles and the oven front all disappeared into one blank panel.

**What it mirrors is what makes it metal, not its color.**  It is a real [metal](materials.md#metals)
now, `metal 'iron'` brushed, which shows nothing of its own and gets all its brightness from what it
mirrors.  That is also the only reason an appliance is recognizable across a room — it carries a dim,
distorted picture of that room on its door.  Every bare metal in the libraries is a real one: R2's
aluminum dome and chrome, the instruments' hardware and strings, a door's brass, a car's chrome, a
locomotive's copper and brass, a lamp's cast alloy.

##### A door reveal has to be deep enough to cast a shadow

The same lesson in a different place.  Cabinet fronts stand proud of their carcass and the gaps
between them are what say there is more than one door; at first those gaps were 0.8 inches and a
run of four units rendered as a single wooden slab.  The gap has to be wide enough, and the front
proud enough, to put a shadow line in it — and the light has to come from the side, because a kitchen
lit from overhead has no shadow in any of its reveals and reads as a painted wall.

##### The bed's mattress is white and only the cover takes the cloth

Drawn all one material — which is what passing `cloth` for the whole bed gives you — a made bed comes
back as a single rounded slab with two lumps at one end.  The cover is there; it is just the same
color as what it lies on, so nothing in the picture says the bed is made rather than bare.  Bedding is
white anyway, and it is the one place in this library where a fixed material is more right than an
argument.

`Bed`'s arguments are `(wide, cloth, coat)`, the same order every upholstered piece here uses, and it
is worth reading twice: handed a walnut as the second, a bed renders perfectly happily with a plank
for a coverlet.  The mattress's exponents are also small — 0.16, not the 0.28 the first attempt used,
which came out rounded like something inflatable.  A mattress is a box whose edges have been softened.

The width is the mattress size — 38 is a twin, 54 a full, 60 a queen, 76 a king — and the length is
eighty whichever you ask for, because a bed is made longer only for taller people and not for wider
ones.  The mattress top is at **twenty-five**, and the nightstand is **twenty-five** too: the one
dimension in this library taken from another piece rather than from a person, so that what is on it
can be reached from the bed without sitting up.

##### A wardrobe needs a cornice and a bookcase does not

A carcass that stops dead at its top edge looks unfinished at seventy-two inches in a way it does not
at a sideboard's thirty-two, because the top is above the eye and what you see is the underside of
nothing.  The overhang is what makes it read as a wardrobe rather than as a very tall cupboard.

##### A chair's back posts are its back legs

In one piece, from the floor to the top rail.  That is how a chair is actually made, and it is the
only way it holds together in a render: back legs that stop under the seat, with a separate back stood
on top of them, read as a stool with a board behind it.  The eye picks the join up even where it
cannot see it, because nothing else in a room has that break in it.

##### What a sofa needs that an armchair does not is cushions

An armchair's seat is one cushion's worth wide, so a single upholstered block reads as one.  Stretch
that block to six and a half feet and it reads as a bench with padding on it — there is nothing in it
to say how many people it is for.  The cushions say so, and it is the **gaps between them** that do
the saying, which is why they are separate shapes with real gaps rather than lines cut into one.  The
count follows the length: `floor(long / 30)`, with two as the floor.

Everything else about the sofa is the armchair at another length — the same seat at seventeen, the
same arms at twenty-four, the same back at thirty-one.  A sofa is not a taller chair; it is a wider
one.

##### A bookcase's shelves are counted, not measured

A shelf wants about a foot over it, so the count is what divides into the height and the spacing is
whatever that leaves.  Asking for a fixed twelve inches instead leaves a short remainder under the lid
on almost every height, and a bookcase with one stunted shelf at the top looks like a mistake, because
it is one.

The books are one cube each, stood at an even pitch with uneven widths, so the gaps come out irregular
without anything having to work out where one book ends and the next begins.  Their heights and colors
come from `random` rather than from arithmetic on the index, because arithmetic on an index repeats,
and a repeat down a shelf is the one thing that says at a glance these are not books.

The third number, `books`, says whether there are any — it is a switch, not a count: `1`, the default,
or anything above nought fills every shelf, and `0` leaves the case empty, as `Bookcase(36, 60, 0)`.  The
wood comes after it, so a walnut case of books is `Bookcase(36, 60, 1, FurnitureWalnut)`.

##### Everything with a front faces `+Z`, and getting that wrong is invisible

The sideboard, the bookcase, the wardrobe, the kitchen run and its wall cabinets are all carcasses with
a front and a blank back, and all are built facing `+Z` — so a piece standing against a wall that is
*also* at `+Z` needs `rotate Y 180`.  The bed follows the same rule from the other end: its headboard
is its back, at `-Z`, so the wall goes behind it.  Left out, the fronts face the plaster and the room
gets the back.

This shipped, in two scenes, and it is worth saying why it survived a review: **it does not look
wrong.**  A backwards sideboard is not upside down or floating or the wrong color; it is a plain
wooden panel where the piece's only detail should have been, and a plain wooden panel is exactly what
a great deal of furniture looks like.  Nothing in the picture says anything is missing.  The check is
to go and find the detail you know you drew, rather than to look for something out of place.

##### A leg is placed by picking the corner apart, not by turning it

The obvious way to put four legs under a top is to draw one and turn it about `Y` through four
quarters.  **That works only for a square top.**  A quarter turn swaps the two extents, so on a table
longer than it is wide it puts two legs out past the ends and two in under the middle.  Every piece
here picks the corner apart instead, which does not care what shape the top is:

```
for corner in [0, 3] {
    cube {
        scale [1.375, 12.5, 1.375]
        translate [(corner % 2 * 2 - 1) * (long / 2 - 3.375), 12.5,
                   (floor(corner / 2) * 2 - 1) * (across / 2 - 3.375)]
    }
}
```

This was invisible for as long as both test tables were square.

##### A sky light does nothing in a room with a ceiling

Worth knowing before you furnish a room and wonder why it looks flat.  A [sky light](#daylight) samples
the hemisphere, and from a point on a floor indoors almost every one of those samples ends on plaster —
so it costs its samples on every pixel and returns nothing.  The `the-morning-room` scene was written
with one for two drafts.  Measured on its back wall, out of 166:

| what was taken away | wall |
| --- | --- |
| nothing | 166.2 |
| the `sky light` | 165.9 |
| that, and the sky background too | 152.0 |
| the window instead | 76.0 |

The window is worth 90 of it, the sun the sky background infers for itself is worth 14, and **the sky
light is worth 0.3, which is nothing.**  What lights a room is a window: an area light standing in the
opening, turned into the room.  Give it more than three steps — nine samples cut a wide penumbra into
hard-edged bands that cross the plaster and look for all the world like stray geometry.

##### The apron is worth the two cubes it costs

The apron is the rail under a dining table's top that the legs are joined to, set in from the edge.  A
top on four legs with nothing between them reads as a trestle, and the gap under the edge is the first
thing the eye uses to tell a table from a board laid across supports.  The low table deliberately has
none: it is meant to be seen under, and a rail there would close it up.

#### Aircraft

```
import 'aircraft' { Airliner, LightPlane, Helicopter }

object Airliner(40)
object LightPlane(8)  { translate Z 40 }
object Helicopter(14) { translate Z -40 }
```

| | |
| --- | --- |
| `Airliner` | Swept wings, two engines on pylons, a fin and a tailplane, and a row of windows. |
| `LightPlane` | High wing on a strut, a propeller, and fixed gear. |
| `Helicopter` | A cabin, a tail boom, a main rotor and a tail rotor, on skids. |
| `Hornet`, `Tomcat`, `Hawkeye`, `Prowler`, `Viking`, `Seahawk` | Carrier aircraft of the early 2000s, folded to park or spread to fly; see [Carrier aircraft](#carrier-aircraft). |
| `AircraftWhite`, `AircraftBlue`, `AircraftRed` | Liveries. |
| `AircraftMetal`, `AircraftGlass`, `AircraftTire` | The rest of it. |

**The first number is a length**, as it is for the [vehicles](#vehicles) and the
[vessels](#vessels) — a forty-meter airliner, not one thirteen meters tall.  These are in **meters**
and they **face `+X`**.

There is no season.  For an `Airliner` or a `LightPlane` the second number is **the gear** — `1` unless
said, which puts the wheels down, and `0`, which takes them away — and the third is **which one of that
kind**, the livery: white, blue or red (`0`, `1`, `2`), so `Airliner(40, 0, 2)` is a red airliner in the
air.  A light plane's gear is fixed, as a trainer's is, but it takes the number all the same, and `0`
leaves its wheels off.  A `Helicopter` stands on skids and has no gear to raise, so its second number is
the livery.

##### The wheels are on `y = 0`, even when the wheels are not there

The [vessels](#vessels) put their waterline at nought because a hull has no face it rests on.  An
airplane does have one, so it is back to the usual convention: the wheels are at nought, like a
chair's feet.

**And it stays at nought with the gear up.**  A gear of `0` takes the legs away and leaves everything else
exactly where it was, so a scene can put an aircraft on a runway, raise the gear, and fly it by
translating in `Y` alone.  Retracting the gear by *lowering* the aircraft onto its belly is the other
way to read it, and it would mean every flying scene had to know a number it should not have to care
about.

##### A wing is thin, swept, and made of two panels

The first instinct is to make a wing you can see.  A real one is a couple of percent of its own chord
in thickness, and anything comfortably visible edge-on reads as a plank.  Thin, swept, and with a few
degrees of dihedral — the upward cant that makes the pair a shallow V rather than a crossbar — and the
shape is right before any detail is on it.

**The taper is worth two panels.**  A constant-chord wing is a board.  An inner panel with a wide chord
and an outer one with a narrow one reads as a taper, which is what the eye is looking for — and
because **both are rooted at the same place** and the outer one carries a shade more sweep, its tip
ends up further back and further out on its own.  No arithmetic about where the first panel ended.

##### Mirror the panel; do not also negate its angles

A panel is built on `+Z` and the left one is mirrored with `scale [1, 1, -1]`.  Folding the side into
the angles as well — `rotate Y (-side * sweep)` *and* then mirroring — negates the sweep twice, so one
wing rakes back and the other rakes **forward**.

It is worth knowing because of how well it hides.  The airplane looks like an airplane from almost
every angle; it is only from above that the wings read as a Z rather than a V, and a swept wing seen
in three-quarter view looks swept whichever way it actually goes.  I found it by rendering a plan
view for a different reason.

##### The numbers that are not what they feel like

**An airliner has to stand tall enough for an engine to fit under the wing.**  At 0.062 of its length
to the fuselage axis — about what a 737 really sits at — a nacelle slung under a low wing ends up
*below the ground*, and the pylons hang over nothing.  Real 737s are that low and solve it by
flattening the nacelle; a library is better off standing a little taller and keeping its shapes
honest.

**A helicopter's rotor is wider than the aircraft is long.**  A JetRanger is a shade over eleven
meters nose to tail and its rotor is over ten across.  Drawn from instinct the cabin comes out far too
big — at 0.155 of the length it was four meters wide on a fourteen-meter aircraft — and the blades
look stubby when they are in fact the right length.  Shrinking the cabin is what fixes the rotor.

##### Two things that read as nothing at all

**Glass has to sit above the axis.**  Sized to the fuselage and centered on it, a canopy wraps all the
way round and reads as a band of paint.  Held to the upper half and let out a shade wider than the
skin, the same shape reads as a windscreen with side windows behind it.

**A high wing needs a strut that reaches.**  Tilted a token few degrees it lies flat under the wing,
joining nothing to nothing: the wing still floats and the strut reads as a rod somebody left there.
It has to run from the bottom of the fuselage out to half span, at whatever angle that takes.

And the windows are what make an airliner an airliner rather than a missile.  One row down the side
gives the fuselage a scale nothing else does — without them a tube with wings could be four meters
long or forty, and the eye has no way to tell.

##### Carrier aircraft

```
import 'aircraft' { Hornet, Tomcat, Hawkeye, Prowler, Viking, Seahawk }

object Hornet(1)                        // folded, parked
object Tomcat(75)  { translate Z 20 }   // overswept, parked
object Hawkeye(0)  { translate Z 45 }   // spread, flying
```

Six types a carrier carried in the early 2000s, each the type it is rather than a length and a livery,
to its published length, span and height, in Navy gray:

| | | Long | Across | Folded |
| --- | --- | --- | --- | --- |
| `Hornet` | F/A-18C, twin fins canted out, leading-edge extensions to the cockpit | 17.07 m | 12.31 m | 8.38 m |
| `Tomcat` | F-14A, wings swinging at the edge of the broad glove | 19.1 m | 19.55 m at 20° | 10.15 m at 75° |
| `Hawkeye` | E-2C, her rotodome with VAW-123's spiral on it | 17.56 m | 24.56 m | 8.94 m |
| `Prowler` | EA-6B, four seats under one canopy, a pod on her fin | 18.24 m | 16.15 m | 7.87 m |
| `Viking` | S-3B, high wing, engines in pods, a fin that folds | 16.26 m | 20.93 m | 8.99 m |
| `Seahawk` | SH-60F, her blades folded aft along her boom | 15.26 m | 16.36 m rotor | 12.47 m long |

The number is how they stand.  For all but the Tomcat it is `1` (unless said) to fold them, as they are
parked, and `0` to spread them to fly.  The Tomcat's wings swing rather than fold, so hers is the sweep in
degrees: 20 spread, 68 swept in flight, and 75 — oversweep, past what she flies at, over her tailplanes — to
park her.  Like the rest here they face `+X` and stand on their wheels at nought.

**A parked carrier aircraft is mostly how it folds.**  From the air that is nearly all you see of it.  A
Hornet's outer wings stand up from a third of the way out; a Prowler's do the same a little further in, and
a Viking's go on over her back until they cross.  A Hawkeye's are turned on edge and laid aft along her
sides under her dome, so she parks in half her width.  Drawn with their wings out, a carrier's rows came out a
solid crush of wings.  Each is built of thin plates drawn in plan — wings, tailplanes, fins — on a body of
ellipsoids, because from above or across a flight deck the planform is what tells one from another.

#### Spacecraft

```
import 'spacecraft' { Shuttle, Satellite }

object Shuttle(37)
object Satellite(6) { translate [0, 0, 60] }
```

| | |
| --- | --- |
| `Shuttle` | An orbiter: double-delta wing, a fin, three engines and a black belly. |
| `Satellite` | A bus, two solar wings and a dish. |
| `ShuttleEnterprise` | OV-101 at her own size, her doors open or shut, as in 1977 or as she would have flown. |
| `ShuttleArm` | Her Remote Manipulator System, jointed, in her own frame. |
| `SpinSatellite`, `SatelliteCradle` | A drum satellite of the 1980s and the sunshield cradle it rode in. |
| `Voyager` | Voyager 1 at its own size, its dish aimed `+X`, as it has flown since 1977. |
| `SpacecraftTile`, `SpacecraftBelly`, `SpacecraftHull` | What they are made of. |
| `SpacecraftGlow`, `SpacecraftEmber` | And what glows. |

**The first number is a length**, in **meters**, facing **`+X`**, like the [vehicles](#vehicles), the
[vessels](#vessels) and the [aircraft](#aircraft).  Both take a variant after it and do nothing with
it — there is one orbiter and one satellite, each in its own materials — so that a call written the way
the other libraries' calls are written serves for these too.

##### The origin is the middle of the craft, and that is the third answer

Every library here has had to say where nought is.  Furniture stands on the floor, so its feet are at
nought.  A [vessel](#vessels) has no face it rests on, so its **waterline** is.  An
[aircraft](#aircraft) does have one, so it is back to the wheels.

**A spacecraft rests on nothing and floats in nothing.**  There is no ground under it and no surface
through it; the only thing it really has is an attitude.  So the origin is the craft's own middle, on
its centerline, and what that buys is that `rotate` turns it about itself.  Put the datum anywhere
else and every roll swings the craft through an arc as well as turning it, and a scene that wants one
tumbling has to undo the swing by hand.

##### One light and no fill

This is the real difference from every other library here, and it is a lighting problem rather than a
modeling one.  On the ground, half of what you see is light that has bounced — off the road, off a
wall, off a sky that is itself a lamp the size of the world.  In orbit there is a sun and there is
black, and a shape that reads perfectly well on a runway can go to an unreadable silhouette.

So these carry a **higher `ambient` than anything else in these libraries**, which is a cheat and is
worth naming as one: it stands in for the light a real spacecraft gets from the planet under it, which
is not nothing — earthshine is bright enough to read by.

**And a glow is a material, not a light.**  An engine bell or a window reads as lit from inside if it
carries a bright color at `ambient 1`.  Making it a real emitter costs a medium and buys nothing at
this distance, for the reason the [outdoor lights](#outdoor-lights) give.  It also owes nothing to
where the sun is, which is the point: an engine that dims when the craft turns away from the light is
an engine that is not lit.

##### A nose is an ellipsoid, not a superellipsoid

A superellipsoid is the right shape for almost everything else in these libraries because it is a box
with its edges taken off — and that is exactly what makes it wrong for a nose.  It keeps its section
all the way to its ends, so a nose built from one is a rounded cylinder butted against a rounded
cylinder, and reads as two lumps in a row rather than one body that tapers.  An ellipsoid narrows to
its ends, which is what a nose does.

##### An extrusion's thin axis is `Y`, and the scale happens before the turn

A delta wing is one extrusion and not two swept panels: a delta's leading and trailing edges meet at
the tip, and no amount of sweep on a constant-chord plate gets there.

An extrusion's path lies in `X`–`Z` and it grows along `Y`, so **a plate on edge is scaled thin in `Y`
and then stood up** with `rotate X -90`.  Scaling the third number instead looks right — the plate does
end up thin in `Z` — and makes it a slab as thick as the ship is long.

**And a leaned plate does not reach as far up as it is tall.**  Two turns about `X` compose into one,
so a plate leaned out at forty-eight degrees keeps only cos(48) of its height and spends the rest going
outward.  A strut built to reach something above it and leaned stops short of it, ending in mid-air
under what it was supposed to be holding up.

##### The shuttle Enterprise

```
import 'spacecraft' { ShuttleEnterprise, ShuttleArm, SatelliteCradle }

object ShuttleEnterprise(1)
object ShuttleArm(15, 82, -100, -45)
object SatelliteCradle(1) { translate [-4.6, -1.37, 0] }
```

OV-101, the first orbiter NASA built, named *Enterprise* after the starship by a write-in campaign: she flew only
in 1977's Approach and Landing Tests, carried up on a 747 over the Mojave and let go to glide home, and never went
to space.  She is drawn at her own size — 37.24 m from her nose to her fin's tip and 23.79 m across her wings — so
she takes no length; she faces `+X` with her port side to `+Z`, and her origin is the middle of her length and of
her fuselage's height, as the rest of this library's are.

`ShuttleEnterprise(doors, cone, flown)`: `doors` swings her payload bay doors open, `1` fully (175.5°), their
radiators on their inner faces; `cone` puts on the tail cone of her first three free flights in place of her
three main engines and the pods' two; `flown` dresses her as she would have been had she gone to space, black
tile over the top of her nose and round her windows as an orbiter wore it, and `0` as she was in 1977 — white
but for her belly and her nose's lower front, with the air data boom ahead of her nose.  All three are `0`, `0`
and `1` unless said.  Her name and her country's are lettered as she wore them in 1977, "United States" down
each side with the flag forward of it, "USA" over the flag on her port wing and NASA's logotype on her starboard
one, in Arimo, a face with Helvetica's proportions, which the renderer fetches for itself.

Her outline is NASA's: half-widths, tops and bellies traced station by station from the Space Shuttle News
Reference's dimension drawing, at the one scale that gives her length, her span and her bay alike; her thermal
zones from NASA's drawing of the orbiter's tile and its photograph of *Challenger* from above on STS-7; her
markings from NASA's photographs of her in 1977.

**Every station is one shape.**  Each is two superellipses about one height — an oval at her nose, and along her
bay a flat belly, straight sides and her doors' ellipse over the hinge line — sampled at the same angles at
every station, so that a place on one runs to the same place on the next.  Built from separate pieces whose
proportions changed along her, her forward fuselage came out with a crease down each side.

**Her wings are two halves.**  The upper half is white and the lower black, each lofted from root to the
glove's break to the tip: a decal laid from above paints whatever faces up within its reach, and a wing's two
faces lie too close together for any reach to tell apart.

`ShuttleArm(yaw, pitch, elbow, wristPitch, wristYaw, wristRoll)` is her Remote Manipulator System, Canada's arm,
50 ft long and 13 in thick, in her own frame — place it as she is placed.  Its shoulder stands on her port sill,
and with every angle nought it lies stowed aft along it.  `yaw` swings it inboard over the bay, `pitch` raises
the upper arm, `elbow` turns the lower arm on in the same sense, so a negative elbow folds it back down, and the
wrist pitches, yaws and rolls the end effector.

`SpinSatellite()` is a spin-stabilized communications satellite of the early 1980s, a drum of cells on its
upper stage, and `SatelliteCradle(open)` stands one in the clamshell sunshield cradle it rode up in, the
sunshield's halves swung out by `open`.  Its origin is the cradle's floor; in her bay that is 1.37 m under her
middle, so a cradle in the bay's aft half stands at `translate [-4.6, -1.37, 0]`.

The ship that used to be part of this library now has one of her own, built in far more detail:
see [Star Trek](#star-trek).

##### Voyager 1

```
import 'spacecraft' { Voyager }

object Voyager()
```

Voyager 1 -- and Voyager 2, its twin -- as it has flown since 1977: sent past Jupiter and Saturn, in
interstellar space since August 2012, and in November 2026 one light-day from Earth, the first thing people have
made to go so far.  It is drawn at its own size, in meters, and takes no arguments.  Its dish faces `+X` -- the
dish's boresight is the line home -- with the science boom out `+Z` and the generators' boom `-Z`.  Its origin is
the middle of its ten-sided bus.

Its sizes are those in NASA's 1977 press kit (release 77-136):

- the dish, 3.66 m across;
- the bus, 1.78 m across its flats and 47 cm high;
- the 13 m magnetometer mast, with a sensor at its tip and another 6 m in;
- the two 10 m radio astronomy whips;
- the generators, 40.6 cm across their fins.

Everything else was laid, part by part, beside the [Jet Propulsion Laboratory's own 3D model](https://science.nasa.gov/resource/voyager-3d-model/)
of it, and checked against photographs of the Smithsonian's
[full-scale mock-up](https://airandspace.si.edu/collection-objects/voyager-spacecraft-replica/nasm_A19772728000)
(A19772728000).  The whips are the press kit's length; JPL's model draws them less than half as long.  The scan
platform stands as that model has it, its cameras looking `-Y`.  Nothing downloaded is part of this repository.

**It is nearly all black.**  The bus, the instruments and their booms wear black blanketing.  Only the dish, the
mast, and the gold of the record and the infrared mirror show against space.  The dish faces the Sun, so a camera
with the Sun in its picture sees the craft from its dark side.  Light it as space does: a dim `sky light` for the
light of the stars and the galaxy, and `scale ambient by 0`.  A directional fill instead casts the bus's shadow
hard across the dish, which no light from the whole sky could.

#### Apollo

Apollo 11 as it flew in July 1969: the Saturn V that launched it, the command and service modules Columbia, the
lunar module Eagle, the launcher they stood on at Pad 39A, and what Armstrong and Aldrin set out at Tranquility
Base.  Every stage and every craft is a primitive of its own, so each can be rendered alone.

```
import 'apollo' { SaturnV, ApolloLM }

object SaturnV()
object ApolloLM() { translate X 20 }
```

| | |
| --- | --- |
| `SaturnV` | The whole vehicle on its hold-downs, or its stages drawn apart. |
| `SaturnIC` | The first stage, with the foot of the interstage it keeps. |
| `SaturnInterstageI` | The interstage between the first and second stages, with the ullage rockets. |
| `SaturnII` | The second stage. |
| `SaturnInterstageII` | The cone between the second and third stages, which stays with the second. |
| `SaturnIVB` | The third stage. |
| `SaturnIU` | The instrument unit. |
| `ApolloSLA` | The adapter the lunar module rode in, under the spacecraft. |
| `ApolloLES` | The launch escape tower, with the boost protective cover over the command module. |
| `ApolloCSM` | Columbia, the command and service modules docked as one, as it flew round the Moon. |
| `ApolloCM`, `ApolloSM` | The command module and the service module apart. |
| `ApolloLM` | Eagle, the lunar module. |
| `ApolloLMDescent`, `ApolloLMAscent` | Its two stages apart. |
| `ApolloFlag` | The flag as it stood at Tranquility Base. |
| `ApolloPSEP`, `ApolloLRRR`, `ApolloTVCamera`, `ApolloSolarWind` | The seismometer, the laser reflector, the television camera and the solar wind sail. |
| `ApolloMobileLauncher` | The mobile launcher: its base, its tower and their nine service arms, the hold-down arms and tail service masts. |
| `MlPedestals` | The six mounts and four columns the launcher stood on at the pad. |

**It is written in meters, standing up the stack**: `+Y` is the way the rocket climbs, the axis Apollo's own
drawings call `+X`.  **Each piece's origin is the middle of the face it stands on in the stack**, so a piece
rendered alone stands upright on the ground at its origin, and the whole vehicle is the pieces set one on
another.  **Its `+X` is the side the crew's hatch is on**, the side Apollo calls `+Z` and the lunar module's front
faces, so these craft face `+X` as the other spacecraft do; **its `+Z` is the crew's left**.  Each piece is drawn
in inches at its makers' own stations and turned into meters at its end, so that every number in the library
can be found where it came from.

The pieces' origins, and what hangs under them:

- `SaturnV` and `SaturnIC`: the plane of the hold-downs, station 113.31.  The F-1s' bells hang 5.80 under it,
  and the fins reach 9.6 out.  The whole vehicle is 110.6 from the bells to the escape tower's tip (363 ft).
- `SaturnII` and `SaturnIVB`: where each stands on its interstage.  Their J-2s hang 4.90 and 2.78 under it.
- `ApolloSM` and `ApolloCSM`: the middle of the service module's aft end.  The main engine's bell hangs 2.97 under
  it.
- `ApolloCM`: the lowest point of its heat shield.
- `ApolloLES`: the plane of the tower's feet.  The boost protective cover reaches 2.11 under it, over the command
  module.
- `ApolloLM` and `ApolloLMDescent`: the plane of the footpads' bottoms, with the legs down.  `ApolloLMAscent`: its
  own bottom, the plane it parts from the descent stage on.

The numbers, all of them optional, run from 0 to 1 unless said, so that each may be turned part way in an
animation:

- **`SaturnV(thrust, apart, plume, open, panels, tower, cover)`.**  `thrust` lights the first stage.  `apart` opens
  a gap of that many meters at each plane the vehicle came apart at in flight, so that it can be laid out stage by
  stage.  `plume` 0 lights the F-1s without the column of flame under them, for a scene to draw its own flame where
  it meets something.  `open` swings the adapter's panels out that many degrees, and `panels` 0 leaves them off, as
  they were thrown away.  Inside the adapter Eagle rides with its legs folded.  `tower` jettisons the escape
  tower: part way, it climbs away on its lit jettison motor, about 20 m by the end of the motor's one-second burn,
  tipping as the motor's slanted thrust turns it; at 1 it is gone.  `cover` 0 leaves the boost protective cover
  off, so that Columbia shows under the tower.
- **`SaturnIC(thrust, retro, plume)`, `SaturnInterstageI(ullage)`, `SaturnII(thrust)`, `SaturnInterstageII(retro)`,
  `SaturnIVB(thrust, ullage)`.**  `thrust` lights each stage's engines.  `retro` fires the retrorockets that slow
  a spent stage away from the rest, and `ullage` the small rockets that settle the next stage's propellants.
- **`ApolloCSM(probe, hga, aim, thrust)`.**  `probe` 0 takes the docking probe off, as it was once the crew had
  opened the tunnel.  `hga` swings the high-gain antenna out from its stowed place, and `aim` turns its dishes.
  `thrust` lights the main engine.  `ApolloCM(probe)` and `ApolloSM(hga, aim, thrust)` take the same numbers.
- **`ApolloLES(bpc, thrust)`.**  `bpc` 0 leaves the boost protective cover off.  `thrust` lights the jettison
  motor's nozzles.
- **`ApolloLM(legs, rise, descentThrust, ascentThrust, landed)`.**  `legs` 0 folds the legs, as Eagle rode in the
  adapter.  `rise` lifts the ascent stage that many meters off the descent stage.  The two thrusts light each
  stage's engine bell.  `landed` 1 makes the descent stage Tranquility Base's: the contact probes bent along the
  ground, the equipment rack let down and its bay opened.
- **`ApolloMobileLauncher(arms, lift, armsLow, armsHigh, crewArm)`.**  `arms` 1 has every service arm at the vehicle,
  0 swung back against the tower.  `lift` 1 releases the hold-down arms and swings the tail service masts up, as
  from the first inch of motion.  The last three override `arms` for the three low arms, the five inflight arms and
  the crew access arm, which went back at different times.  At the moment of launch it is
  `ApolloMobileLauncher(1, 0, 0, 1, 0)`.  Its origin is the vehicle's axis on the deck, and the tower stands on
  `+X`.  The vehicle's hold-down points are 10 ft over the deck, so `SaturnV() { translate Y 3.048 }` stands the
  vehicle on it.

**Every engine has its exhaust.**  The solid motors -- the retrorockets, the ullage rockets, the escape tower's
motors -- trail glowing smoke when lit, white-hot at the nozzle and thinning and spreading as it goes.  The J-2s,
the service module's engine and Eagle's two give the faint glow that rocket exhaust gives in near vacuum.  Each
exhaust is a medium inside a cone hugging its jet, and no two cones overlap: a ray inside two media at once is
charged for only one.  Every cone a ray passes through costs a level of trace depth, so a scene that looks
through one exhaust at another, or past several, needs `context { trace depth 12 }`.

The sizes come from NASA's own documents:

- the Apollo 11 press kit (release 69-83K);
- North American Rockwell's *Command and Service Module News Reference*;
- Grumman's lunar module *News Reference*;
- the *Saturn V Flight Manual* (MSFC-MAN-504) and the Saturn V *News Reference*;
- the flight evaluation report of AS-506, Apollo 11's own Saturn V, and Apollo 10's *Technical Information
  Summary* (AS-505), for where the third stage's attitude-control modules stood.

Each piece was laid beside NASA's own 3D models of the Saturn V and the lunar module, rendered from the same
cameras.  NASA's photographs of Apollo 11 settle what the documents leave out: the paint, the foil, which way each
part faces.  Where the things set out at Tranquility Base stood, how big each was and which way it faced is the
*Apollo Lunar Surface Journal*'s photogrammetry of the site.  Where sources disagree, the documents win, then the
photographs, then the models.  Nothing downloaded is part of this repository.

**The command module's cone is a mirror**, aluminized Mylar laid in strips.  The service module is bare aluminum
and much of the lunar module is wrapped in foil, both rougher mirrors.  A mirror shows what is round it, so
against a black background they come out black.  Give them something to reflect, a gray backdrop or a room,
unless the scene is in space.

Six scenes in `gallery/Local/showcase` show them:

- `liftoff-from-pad-39a.igl`: the launch from Pad 39A.
- `staging-over-the-atlantic.igl`: the first stage falling away from the second 67 km up, its retrorockets and
  the second stage's ullage rockets firing.
- `tranquility-base.igl`: Eagle on the Moon, from where Armstrong stood for one of his photographs.
- `eagle-meets-columbia.igl`: Eagle's ascent stage coming back to Columbia over the Moon, the Earth beyond, as
  Collins photographed it.
- `the-saturn-v-laid-apart.igl`: the vehicle laid along a hall, as at Kennedy's Apollo/Saturn V Center.
- `apollo-11-piece-by-piece.igl`: every piece upright, side by side, at one scale.

#### Star Trek

Star Trek's ships.  For now that is the starship from the original series, the *Enterprise*.

```
import 'star-trek' { Enterprise }

object Enterprise(289) { rotate Y 30 }
```

| | |
| --- | --- |
| `Enterprise` | The starship from the original series: saucer, dorsal, secondary hull, pylons and nacelles. |
| `EnterpriseSaucer`, `EnterpriseSecondaryHull` | Her two halves, in the plans' own frame. |
| `EnterpriseNacelle`, `EnterpriseImpulseEngines` | Two of the parts they are built from. |

She keeps the [spacecraft](#spacecraft)'s conventions: **the first number is a length**, in
**meters**, she **faces `+X`**, and her origin is **her own middle**, so she turns about herself and
stands beside a shuttle at the right size.  289 is the published figure, and `long` scales her whole.
The second number, `variant`, is there for the same uniformity and does nothing.

##### Built from the plans, and from the model where they disagree

Every part was traced from Franz Joseph's *Star Trek Blueprints* (1975), his Booklet of General
Plans: the saucer's profile, cutaway, top and bottom views, the secondary hull's profile, top, bottom
and rear views and the cutaway of its nose, the dorsal's section, the pylon, and the nacelle's
profile, top and bottom.  The traced outlines are fitted, not eyeballed -- the secondary hull's body
lands within about a hundredth of a unit of the drawn outline from the deflector housings to the
hangar doors -- and each part was checked by laying the drawing over an orthographic render of it.

**Where the plans and the studio model disagree, the model wins.**  The model is the
[Star Trek Starship Enterprise Studio Model](https://airandspace.si.edu/collection-objects/model-starship-enterprise-television-show-star-trek/nasm_A19740668000)
(A19740668000, gift of Paramount Pictures Inc.) in the Smithsonian's National Air and Space Museum,
and its photographs were matched by fitting a camera to each one on points of the ship, so a detail
seen only in a photograph lands where the photograph puts it.  From them come:

- the recess the control reactor stands in (the plans draw none), the reactor itself, the
  intercoolers' height, the webs that close them, and the vents;
- the hood round the hangar doors -- a shell of even thickness -- the ribbed doors, the light above
  them and the dark wall they stand against;
- the homing beacon's size and its green, the strip it stands at the end of (FJ draws only its edges)
  and the red lamp on it, and the lights along the hangar deck's edge;
- the grilles along the pylons, the vents in the side tabs, the panel under each nacelle, the hatch
  under the fantail, the darker rib on the saucer, the four lighted panels on top of it, and the
  landing gear doors underneath;
- which windows are lit, the forward group of windows round the saucer's rim, the gold strip in
  each arc of windows under it, and the windows the plans leave out: round ports under the saucer and
  on its rim, and a small dark one either side;
- where the markings differ from FJ's, their size and place: the registration under the saucer, and
  the pennants and registrations on the nacelles.

##### A material on the object paints the hull, and only the hull

The plating has no material of its own, so it takes what the scene gives the object -- and every part
that names its own color keeps it: the deflector's orange, the copper of the inner cups and the
antenna, the bronze of the Bussard domes, the sensor domes, the darker gray of the rib on the saucer,
the gold of the strips under it, the dark of the unlit windows, and the matte gray of the vanes, the
reactor's recess, the vents, the grooves, the nacelles' hoods, the pylons' grilles, the tabs' vents and
the wall behind the hangar doors.

```
import 'star-trek' { Enterprise }

object Enterprise(289) {
    material { pigment [0.80, 0.81, 0.80]  ambient 0.22 }
}
```

Unpainted, she is the renderer's default gray, 0.40, which shows as 0.66 with gamma on.  Over a planet
with one sun, give her a little more `ambient` than that or a dim fill from below, for the
[spacecraft](#spacecraft)'s reason: in orbit, the side away from the sun has nothing falling on it but
the light off the world below.

##### Her markings survive a repaint

Her name and registration on the saucer, the registration under it, the name along the keel, the
pennants on the hull and the nacelles with their registrations, and the outlines of the doors,
panels and hatches are [decals](materials.md#decals), held in a material that inherits --
`material inherited { decal { .. } }` -- so a material on the object repaints the plating and leaves
every marking where it is.

The lettering is set in "Federation Starfleet Hull 23rd", a face whose own name table credits it as
AmarilloUSAF, (c) 1994 Tom C. Lai: shareware, whose terms prohibit passing it on, so it is not part of
this repository.  To letter her in it, import a copy of your own into the font catalog:

```bash
RayTracer fonts --import 'Federation Starfleet Hull 23rd' path/to/Federation_Starfleet_Hull_23rd.ttf
```

Without it the lettering [falls back](fonts.md#falling-back-to-another-font) to Orbitron, which Google
Fonts carries and the renderer fetches for itself.  Orbitron is the wider of the two, so the lines run
a little longer in it.

##### A glow counts the lights

The impulse ports, the homing beacon, the bow light, the running lights above and below, the lighted
panels, the red lamp on the strip, the hangar's light, the lights along its deck and the lit windows are
materials at `ambient 1`, and each shows its own color under one white light.  **Every light adds its
own ambient**, in proportion to its color, so a second light at full strength makes a glow twice as
bright -- and a pale glow goes to white -- while a dim fill adds only a little.  The lit windows glow
a yellow warm white, as the studio model's photograph.

##### Her own frame

The parts are written in the plans' units with **`+X` aft**, the saucer's axis on `Y` and its rim at
`y = 0`; in those units the saucer is 12.625 across and the ship 29.61 long.  `Enterprise` turns her
about, moves her middle to the origin and scales her to meters, so a scene that wants the whole ship
never sees that frame.  It is there for a scene that wants one part on its own:
`object EnterpriseNacelle` is a nacelle with its axis on `X` and the pylon's chord at its origin.

#### Star Wars

Star Wars' machines: the astromech droid R2-D2, Luke's X-wing, Red Five, with him in its socket, the
Empire's TIE fighter and Darth Vader's TIE Advanced, and Han Solo's Millennium Falcon.

```
import 'star-wars' { R2D2 }

object R2D2(3, 30) { scale 0.0254 }
```

| | |
| --- | --- |
| `R2D2` | The astromech droid: dome, body, the two outer legs, and the center leg and foot. |
| `R2Dome`, `R2Body` | His dome, with its panels, radar eye and fixtures, and his body with its panels, vents, arms and ports. |
| `R2Leg`, `R2Foot` | An outer leg, `side` one for his left and minus one for his right, and a foot. |

**He is written in inches, and a scene unit is an inch**, the way the [furniture](#furniture) is: every
published figure for him is in inches, so the numbers in the library can be checked against them
directly.  A scene in meters scales him by `0.0254`, as the example does.  **He stands on `y = 0` and
faces `-Z`**, his left on `+X`, and stands 43 tall to the top of his dome.

**`legs` is two or three.**  On two he stands upright with his center foot tucked up under him.  On
three his body tips back eighteen degrees about his shoulders, his outer legs lean fifteen the other way
about the pivots in their feet, and his center leg runs out until its foot stands flat on the ground just
ahead of the other two -- worked out from the tilt, so all three feet are always on the ground.
**`dome` turns his dome**, in the scene's unit of angle; positive turns it to his right, as `rotate Y`
would.  **`weathered` is how long he has been out**, from 0, as clean as the day he was finished, to 1:
grime in his panel seams and round his fittings, sand settled on whatever faces up and kicked up over
his feet and lower legs, and the white and blue worn through to the aluminum on his edges.  It is his own
materials [weathered](materials.md#weathering-a-model) where they are; `object R2D2(2, 0, 0.6)` is a few
days in the desert.

##### Built from the drawings, and from photographs where they disagree

His masses come from published measurements -- the dome 18.25 across, the legs 31 tall, the whole of
him 42.5 to 43 -- and the proportions they leave open from a front elevation, the 1977 production
drawings' side elevation and a five-view drawing of the finished droid, each laid over an orthographic
render of the model.  His details come from photographs, of the finished droid and of a fan-made one,
each matched by fitting the camera that took it to things the model already has right -- his dome's
stripe and the ring of its top panels -- so a panel seen only in a photograph lands where the
photograph puts it.  Where the drawings and the finished droid disagree, the finished droid wins.  None
of them is reproduced here.

Everything is modeled rather than painted on: the dome's panels are separate pieces with seams round
them, the body's panels are grooves cut into it, and the vents, arms, coin slots and returns, the
power couplers, the octagonal ports, the radar eye's coated lens, the holoprojectors and the logic
displays, the shoulders' hubs, the legs' brackets, pistons and grooves, the booster covers, the ankle
cylinders, the hoses and the feet with their paneled sides, plates and slotted soles are all geometry.  That is what lets him be
looked at from anywhere, and it is also what he costs: about a minute for an 800 x 600 picture of him
filling the frame under an area light.

##### Lit from behind, he needs a rim

His white is a gloss paint, so from the front with the light behind him it shows only a sliver of edge.
`gallery/Local/showcase/tatooine.igl`, with two suns low behind him, lights him for that the way a
photographer would: the suns' light given again a little stronger, and a spotlight behind him narrowed
to his dome and shoulders with a steep `fade` so that its cone dies before reaching the sand beyond him.

##### Red Five

```
import 'star-wars' { XWing }

object XWing(1, 0, 0, 0.6) { scale 0.3 }
```

| | |
| --- | --- |
| `XWing` | Luke's T-65B X-wing as it flew in A New Hope: S-foils, landing gear, canopy, the squadron's markings, R2-D2 in his socket and a pilot under the glass. |
| `XWingWing`, `XWingEngine`, `XWingCannon` | One wing with its engine and cannon, built as the upper port wing and turned open, and the engine and laser cannon on their own, each along `X`. |
| `XWingFuselage`, `XWingCanopy`, `XWingPilot` | The body from nose cone to rear plate, the framed canopy hinged at its back, and the pilot in his seat. |
| `XWingGround` | How far under its middle the ship stands on its gear: 2.05. |

**It is written in meters**, unlike the droid -- 13.4 from the tip of its nose to the ends of its exhausts, the length
StarWars.com gives -- with **`+X` its nose, `+Y` up and `+Z` its port side**, and its origin the middle of its
length on the plane its wings fold to.  R2-D2 stands in the socket behind the canopy at his true size.

`XWing(foils, gear, canopy, weathered, red, thrust)` takes six numbers, every one of them optional, and all but `red`
running from 0 to 1, so that each may be turned part way in an animation:

- **`foils`** opens the S-foils: 0 folds the wings flat in pairs, their engine housings touching; 1, the default,
  locks them in attack position, 11.8 degrees from the level.
- **`gear`** lowers the landing gear, 0 by default.  Each leg drops out of a bay closed by split doors cut from the
  hull itself, so that up, the hull shows no seam: the main legs from under the lower engines and the nose leg from
  under the fuselage.  The doors swing open over the first third of the way, and the legs then telescope down onto
  long, narrow skids, their leading ends turned up; down, they stand the ship on `y = -2.05`, whatever its wings,
  so `translate Y XWingGround` stands it on the ground.
- **`canopy`** opens the canopy, its front swinging up about its back to 40 degrees.
- **`weathered`** is how long it has flown: grime gathered in its seams and round its fittings, the paint worn to the
  metal on its edges, streaks of dirt run aft over its wings and fuselage, and soot darkens its exhausts.  At 0 it
  is factory clean and costs nothing; at 0.7 a picture of it takes about seven times as long.
- **`red`** is its number in Red Squadron, 5 by default: as many short stripes as that stand behind the L on each
  wing.  On screen the count changed from shot to shot, two, three or five, as the models stood in for one another.
- **`thrust`** lights its engines, the pink-orange glow in their throats of a ship in flight.

##### Measured from photographs of the studio model

There is no published drawing of the filming model, so its shape was measured from Heritage Auctions' photographs of
the Red Leader hero model, one of the four built for the film and unaltered since: from above, below, behind, ahead
and to one side.  The five were measured together -- each photograph's camera, its place, its turn, its lens and the
middle of its picture, and the ship's layout, fitted at once to seventy-odd features seen in them -- to two and a half
pixels.  All five show one setting of the S-foils, which is the attack position here.  Where the wings turn about,
which no photograph of open wings can say, comes from a drawing in the reference books' style, which draws the closed
wings lying flat together, and from the Empire Strikes Back miniature photographed nearly closed.  The landing gear,
which the filming model never had, is the full-sized prop's, from StarWars.com's still of it on Dagobah; the markings
are the trench run's, from StarWars.com's still of the studio model seen from above.  None of them is reproduced here.

`gallery/Local/showcase/the-trench-run.igl` flies it down the Death Star's trench.

##### The TIE fighters

```
import 'star-wars' { TIEFighter, TIEAdvanced }

object TIEAdvanced(1)
object TIEFighter(1) { translate [-8, -1.5, 9.5] }
object TIEFighter(1) { translate [-9, -2, -9.5] }
```

| | |
| --- | --- |
| `TIEFighter` | The Empire's TIE/ln as it flew in A New Hope: the cockpit ball with its window, hatch and chin guns, the pylons, and two hexagonal wings of solar panels on their hubs. |
| `TIEAdvanced` | Darth Vader's TIE Advanced x1 as it flew in A New Hope: the same ball on a flat deck with a tail carrying its engines, tapering pylons, and wings bent in three. |
| `TIEBall`, `TIEPylon`, `TIEWing` | The TIE fighter's ball, its port pylon, and its port wing on its own. |

**They are written in meters**, as the X-wing is, with **`+X` their fronts, `+Y` up and `+Z` their port sides**, and
the origin the middle of the cockpit ball, which the pylons and the wings' hubs lie level with.  The TIE fighter's
wings are 8.99 tall, the length StarWars.com gives for it, 7.15 long, and 6.9 apart outside their hubs; Vader's
spans 6.6, stands 4.7 tall from the tip of one bent wing to the other and runs 4.75 from its wings' fronts to its
engines.  The two share one ball, 2.34 across.

Both take the same four numbers, every one of them optional and running from 0 to 1, so that each may be turned
part way in an animation: `TIEFighter(thrust, weathered, hatch, damage)`, and `TIEAdvanced` alike.

- **`thrust`** lights the engines: the TIE fighter's through the hexagonal port at the back of its ball, Vader's in
  the two panels on his tail's after face, white, as the studio model's lamps photograph.
- **`weathered`** is how long it has flown: grime in its seams and round its fittings, and the paint worn to the metal
  on its edges.  The models were kept clean, and a little goes a long way.
- **`hatch`** swings the round hatch on top of the ball open about its back edge, to stand a little past upright.
- **`damage`** is how hard it has been hit: scorches on the ball, and solar panels holed through, their edges burnt
  -- which panels drawn from each wing's own seed, so the two wings differ and every ship of a squadron is holed
  alike.

##### Measured from the studio models

The TIE fighter's shape comes from the studio model's own measures, 36 by 38 by 48 cm (Vaz and Hata, *From Star Wars
to Indiana Jones*, 1994, as tabled by Curtis Saxton's Star Wars Technical Commentaries); the ILM photograph of a wing
square on, which gives the hexagon, its hub and spars; eFX Collectibles' licensed replica, scanned from a Lucasfilm
Archives model and photographed for Rebelscum's review from ahead, behind and three-quarters, which gives the ball
against the wings and the pylons' profile; and archive models photographed at exhibitions, which give the window's
frame, the chin guns' muzzles and the solar panels' fine lines.

Vader's comes from photographs of his studio model in the Lucasfilm Archives, taken for Master Replicas and shared by
Jason Eaton at Modelers Miniatures & Magic, and from the archive's measures, 46 cm across its wings, 33 tall and 32
long.  The two studio models were not built to one scale -- his ball is about a third of his span, where the TIE
fighter's is a quarter of its wings' height -- and on screen they fly together, so his is built about the same ball
and measured against it.  His wings are each three flat sections, the upper and lower bent in 40 degrees, their ends
leaning in so that a wing laid flat would be the TIE fighter's hexagon; the photographs, taken close, disagree with
one another about the bend by a few degrees either way.  None of the photographs is reproduced here.

`gallery/Local/showcase/vaders-flight.igl` flies Vader and two wingmen down the Death Star's trench.

##### The Millennium Falcon

```
import 'star-wars' { MillenniumFalcon }

object MillenniumFalcon(0, 1, 1, 0.7) { translate Y FalconGround }
```

| | |
| --- | --- |
| `MillenniumFalcon` | Han Solo's ship as it flew in The Empire Strikes Back: the saucer with its rim of machinery, the mandibles, the cockpit and its tunnel, the corridors to the docking ports, the round dish, the quad guns above and below, the vents and the engines' grille, the landing gear and the boarding ramp. |
| `FalconCockpit`, `FalconTurret`, `FalconDish` | The cockpit pod with its canopy and tunnel, one gun turret, and the dish, each on its own. |
| `FalconLeg`, `FalconDockingRing` | One leg of the landing gear, and the port docking port: its hexagonal housing round a plain trapezoidal door. |
| `FalconGround` | How far under its middle the ship stands on its gear: 4.1. |
| `FalconRadius`, `FalconTip` | The saucer's radius, 12.8, and how far ahead of its middle the mandibles' tips reach, 21.95. |

**It is written in meters**, as the X-wing is -- 34.75 from the back of its saucer to the tips of its mandibles, the
length StarWars.com gives -- with **`+X` its bow, `+Y` up and `+Z` its port side**, and its origin the middle of the
saucer on the middle of its rim's height.  The saucer is 25.6 across, the cockpit stands out from it to starboard, and
the hull is 5.15 deep from the top gun's flat to the bottom one's.

`MillenniumFalcon(thrust, gear, ramp, weathered, dish, guns)` takes six numbers, every one of them optional and
running from 0 to 1, so that each may be turned part way in an animation:

- **`thrust`** lights the engines' grille round the back of the saucer, blue-white, and the strips of light on the
  corridors and at the mandibles' tips that the ship gained for The Empire Strikes Back.
- **`gear`** lowers the landing gear: two legs from boxes under the hull ahead, two aft, one at the back of the long
  platform under the saucer.  Each leg is a square column with a knuckle in it over an open drum and a broad, sloping
  foot.  Down, they stand the ship on `y = -4.1`, so `translate Y FalconGround` stands it on the ground.
- **`ramp`** lowers the boarding ramp, the outer half of the underside of the arm that runs out to the starboard
  docking port: hinged under the arm seven meters out, it comes down twenty degrees to its foot, resting on the
  ground under the middle of the cockpit, seen from ahead, where low notched walls rise along its sides; a dark
  doorway opens above it, and two pistons, three stages each, stand from its foot up into the arm.
- **`weathered`** is how long it has flown: streaks of grime running out from the middle of the hull, grime in its
  seams and round its fittings, and the paint worn to the metal on its edges.  It costs time: a picture of the ship
  weathered takes many times as long as a clean one.
- **`dish`** turns the dish once round, and **`guns`** both gun turrets.

##### Measured from photographs of the studio model

There is no published drawing of the five-foot studio model as it was refitted for The Empire Strikes Back, so the
ship is measured from photographs of it: exhibition photographs from above, ahead, astern and close in (Starship
Modeler's *Star Wars Hardware Reference*, of the model at the Smithsonian's National Air and Space Museum in 1997, at
the Toledo Museum of Art in 2001 and at Chicago's Museum of Science and Industry in 2007); photographs of its
underside, and of the refit's landing gear marked on it, gathered by 3Dsf.info's notes on the five-foot model; frames
of the ship in flight from the film; and reviews of Bandai's 1/72 and 1/144 kits.  The plan of the saucer and
mandibles is traced from the photograph of the underside; the height it stands at is the full-size set's in Docking
Bay 94, where the bottom of its rim stood about 2.8 meters above the floor.  The guns have four barrels each, as A New
Hope shows them, where the studio model's have two.

Some of it follows drawings instead.  Behind the cockpit, the pod runs straight on aft through a ring to a mitered
bend and the tunnel, as big round as the pod, turns inboard 33 degrees aft of straight across the ship, as 20th
Century Fox's 1976 plan of the full-size cockpit set draws it; its cone narrows as that plan's does, though the pod
is as short as the photograph from above shows it, matched to it by a camera fitted to the saucer's rim and the
mandibles' tips.  The ramp, the low walls along its foot and its three-stage pistons, the height of the arm above it
and the four lamps under the arm are a drawing of the ramp from ahead with a figure for scale, its foot under the
middle of the cockpit; the hexagonal housings of the docking ports and their plain trapezoidal doors are the drawings
of the ship from the side; and the vents' size and places are a five-view drawing's, measured against its saucer.
Every drawing of the ship from ahead shows how far the cockpit stands out, a quarter of it past the starboard docking
ring, and the mandibles' tops and bottoms falling outward across them to a low lip over their bays, as the saucer's
do to its rim; the drawings make the pod 3.1 to 3.7 meters across, and it is the ramp drawing's 3.4.  None of the
photographs or drawings is reproduced here.

`gallery/Local/showcase/docking-bay-94.igl` lands it in Mos Eisley's Docking Bay 94, its ramp down.
`gallery/Local/showcase/youre-all-clear-kid.igl` brings it down on Vader's wing in the trench, with Red Five
running on ahead.

#### Battlestar Galactica

The Colonial Viper of the 1978 series, the fighter the Galactica launches from the tubes along its flanks, and the
Cylon Raider it fights.

```
import 'battlestar-galactica' { Viper, CylonRaider }

object Viper(1, 1) { translate Y ViperGround }
object CylonRaider(1) { translate [0, 6, -20] }
```

| | |
| --- | --- |
| `Viper` | The Colonial Viper: the fuselage with its chisel nose and the intake in it, the canopy and the pilot under it, three engines, the fin, the wings with their cannons, the machinery between the engines, the keel and the landing skis. |
| `ViperEngine`, `ViperWing`, `ViperFin`, `ViperCannon` | One engine, the starboard wing with its strake, the fin and the starboard cannon, each on its own, drawn in feet in the blueprints' frame (below). |
| `ViperGround` | How far under its water line the ship stands on its skis: 2.4 ft, 0.7315. |
| `CylonRaider` | The Cylon Raider: the oval body with the sloped window in its nose, the deck behind it with its domes and aerial, the louvers, the wings either side with their cannons in the slots between, and the engines under it. |

**It is written in meters**, as the X-wing is -- 8.55 from the tip of its nose to the ends of its exhausts, 8.66 to its
wings' trailing edges and 4.44 across its wingtips -- with **`+X` its nose, `+Y` up and `+Z` its port side**, and its
origin the middle of its length on the blueprints' water line, the line they measure every height from, just under
the fuselage's floor.  Its parts are drawn in feet in the blueprints' own frame, and the whole turned into meters at
the end: there `x` is the station, feet aft of the tip of the nose, `y` the height over the water line and `z` feet to
starboard, so every number in the library can be found on the blueprints as it is written.

`Viper(gear, canopy, weathered, thrust)` takes four numbers, every one of them optional and running from 0 to 1, so
that each may be turned part way in an animation:

- **`gear`** lowers its skis: one under the nose and one under each lower engine, each on a leg folding aft into the
  ship.  Down, they stand it on `y = -0.7315`, so `translate Y ViperGround` stands it on the ground.
- **`canopy`** opens the canopy, swung up about its back to 35 degrees.
- **`weathered`** is how long it has flown: grime gathered in its seams and round its fittings, the paint worn to the
  metal on its edges, streaks of grime run back over the wings and the top of the fuselage, and soot darkening the
  engines toward their exhausts.
- **`thrust`** lights its engines: the glow in each exhaust, white-hot at its middle and orange to red toward its
  rim, behind a ring of vanes.

##### Built to the full-size mock-up's blueprints

Universal drew five sheets of blueprints for building the full-size mock-up that stood on the hangar deck set: the
fuselage from either side, from above and from below, its front and back and fifteen sections across it, the port
wing from above, below and inboard, and the fin from either side, ahead, behind and above, every one on a grid of
feet ([Battlestar Wiki](https://battlestarwiki.org) keeps them as *Classic Viper Blueprints* 1 to 5).  Each view was
laid over an orthographic render of the model at the blueprints' scale.  Their hatching gives the colors: the orange
on the fin, the L on each wing, the bands round the engines and the body between them, and the keel; black over the
engines' faces.  The effects miniatures are longer for their size; the mock-up is followed.

What the blueprints leave out comes from a filming miniature photographed by The Prop Gallery, frames from the
series, and Moebius Models' licensed 1/32 kit, which builds the mock-up's version, as Cybermodeler photographed it
built: the chisel nose's whole face is the open mouth of an intake with a grille deep inside, the engines' faces are
open intakes, an orange stripe runs along either shoulder of the fuselage from the nose to the cockpit, and it stands
on three skis.  None of these is reproduced here.

##### The Cylon Raider

`CylonRaider(thrust)` is **in meters too, `+X` its nose, `+Y` up and `+Z` its port side**: 15.4 across its wings and
12.3 from the edge of its nose to the end of its tail, the full-size craft's 50.5 by 41 feet as *The Official
Battlestar Galactica Blueprints* (1978) give them, and 3.2 from the bottom of its engines to the top of its window
block.  Its origin is the middle of its length and span, a meter over the flat of its belly.  **`thrust`**, from 0 to
1, lights the octagonal exhausts at the back of its engines.

Its plan is one oval, widest a little ahead of its middle, and every surface that runs out to the rim is a cone
stretched over that oval, so any two meet in an edge exactly on the rim: the body between the slots, a lens with a
broad arch across its top, and the wings either side, drooping to the rim.  The plan, the sections and the heights
were measured from a three-view drawing (Shipschematics, at the-blueprints.com), scaled to its span; the window, the
deck, the louvers, the exhausts and the markings -- a black band inside the rim of each wing and an outlined green
hexagon -- from photographs of Moebius Models' licensed 1/32 kit, which follows the studio miniature, built and
painted for IPMS/USA's review.  None of these is reproduced here.

Four scenes in `gallery/Local/showcase` show them.  `down-the-launch-tube.igl` and `out-of-the-launch-tube.igl` fire
a Viper down one of the Galactica's launch tubes, seen from behind it and from ahead of it, the tube shared between
them in `launch-tube/launch-tube.igl`; `vipers-and-raiders.igl` sets Vipers on Raiders high over a blue world; and
`a-viper-on-the-pad.igl` stands one on its skis on a pad at the edge of a meadow, its canopy up.

#### Hogwarts

The castle of the films, on its crag over the lake, with the grounds round it and the mountains beyond.

```
import 'hogwarts' { Hogwarts, HogwartsGrounds }

object HogwartsGrounds('summer', 256)
object Hogwarts(0.6)
```

| | |
| --- | --- |
| `Hogwarts` | The castle: every building of it standing where it stands on the crag, the boathouse and its stair at the water, and out on the hills the Owlery, Hagrid's hut with smoke going up from its chimney, the standing stones, the gatehouse, and the Quidditch pitch across the bay. |
| `HogwartsGrounds` | The crag, the ravine the bridge crosses and the hills round them: a height field fourteen hundred meters square, named `'grounds'`. |
| `HogwartsHighlands` | The mountains round the lake, a height field twelve kilometers square, named `'highlands'`. |
| `HogwartsPaths` | The road in from the gatehouse and the path down to the hut, flat stones dropped onto the grounds. |
| `HogwartsLakeWater` | The lake's water, dark with peat, for the [water](#water) library's `Water`. |
| `HogwartsLand(x, z)` | How high the grounds stand at a place, for standing something on them. |
| `HogwartsQuidditchPitch` | The pitch on its own, in its own frame, as `Hogwarts` stands it; see [The Quidditch pitch](#the-quidditch-pitch). |
| `HogwartsQuidditchPlayer` | A player on a broom, in a house's robes, for flying over it. |
| `HogwartsPitch`, `HogwartsPitchTurn` | Where `Hogwarts` stands the pitch, and how far it turns it about Y. |

`Hogwarts(lit, season, wind)`: **`lit` is the share of the windows with a light behind them**, nought by day and
two thirds or so at dusk, each lit window one of three warm lights a little different from one another -- but
the Great Hall is one room, so its windows are all lit alike whenever any are, and all dark when none are;
**`season`** is `'summer'` or `'winter'`, and winter lays snow on whatever faces up, on the grounds and the
mountains as well as the castle; **`wind`** turns the breeze, in degrees about Y from the north-east it blows
toward unless said, and the smoke from Hagrid's chimney and the pennants over the Quidditch stands go with it.  `HogwartsGrounds(season, samples)` and `HogwartsHighlands(season,
samples)` take how fine to sample, 2048 and 1536 unless said: the grounds' crag wants a cell under a meter
for its fissures to read from across the lake, and the mountains, seen from kilometers off, one of fifteen.

**It is in meters, the lake's rest level is `y = 0`, and the castle faces the lake at `-Z`.**  The courtyards
stand fifty meters up on the crag, `HogwartsCourtyard`; the Great Hall is the left end of the front seen from
the lake and the greenhouses the right, and the clock tower and the covered bridge are behind on the left.
Lay the lake with `object Water(12000, 12000, 'calm') { material HogwartsLakeWater }`.  `HogwartsPaths` is a
[field dropped onto](advanced-surfaces.md#dropping-a-field-onto-the-ground) the grounds, so it must stand
beside them, at the top of the scene, as the grounds do.  Out on the hills Hagrid's hut stands at
`(-330, 90)`, the standing stones at `(-305, 205)` and the Owlery at `(-360, 300)`: a forest planted over the
grounds wants drawing back from them, or trees twenty meters tall hide a hut seven high from anywhere but
overhead.  The hut's chimney smokes, a wisp carried off to the north-east.  The Quidditch pitch is across the
bay east of the castle, about `(500, 230)`.

##### Built from the studio's model

The castle in the films is a model, built at 1:24 for the first of them and added to for six more: about
fifteen meters across, which makes a castle of about three hundred and sixty.  It stands now at the studio
tour at Leavesden, where it can be walked round, and that is the source here -- photographs taken all the way
round it, its parts placed by where they stand against one another in them and sized by the 1:24.  None of
the photographs is reproduced here.  Maps of the castle drawn from the books are not followed, since the
model is not the books' castle.

Along the front from the left: the **Great Hall**, a long block under a steep roof with buttresses between
pairs of tall windows, its far gable a great window between two turrets; the **great round tower** at its
end under the tallest cone, a small turret at its foot; an **arcade** of tall pointed arches standing in a
cleft of the crag, with the **boathouse** at the water below it and a stair up the cleft; then a **square
tower** with a spire, a **high hall** with a round window in its gable, and behind them the **Astronomy
Tower**, the tallest, a hundred and sixty-eight meters over the lake, among a crowd of spired turrets; the
**east wing** and its great square tower with a turret at each corner; and the **greenhouses** on a terrace
below the east end beside an octagonal house under a dome.  Behind: ranges round courtyards, the **clock
tower**, and the **covered bridge**, a hundred and fifty-five meters of roofed timber gallery on trestles that
reach down to the ravine's floor, each worked out from the ground under it.

**The cliff breaks off at the walls' foot, and the walls go on down into it.**  The first crag stood back
from the buildings and fell away in a smooth slope, and the castle sat on it like a cake on a plate.  On the
model the rock comes right up to the buildings and they rise straight out of it, so the crag's top is drawn to
the castle's own front and every building's walls run down thirty-six meters below the courtyards, to show
wherever the rock falls away beneath them.  The fall itself breaks off steeply and spreads at its foot, in
three bands with ledges between, standing out in buttresses and falling back in bays -- and on a face that
steep the grain that reads is **vertical**: ribs and gullies are the face standing out and falling back by a
few meters along the edge, which a height field can only say by moving where the face is, not how high.

##### The mountains, and the air in front of them

Mountains rising right behind the grounds made a wall of the whole upper picture, from the lake and from the
air; they rise now from two and a half kilometers out, to six or seven hundred meters, with lower hills
between, so that from the water the castle's spires stand against the sky over them.  What makes them read as
far off is the haze between, and the pictures in the gallery wrap the scene in a box of thin air that
absorbs and glows -- see `gallery/Local/showcase/hogwarts-from-the-air.igl`.  The box casts no shadow, or the
sun would be dimmed for crossing it too.

##### The Quidditch pitch

The pitch of the first two films: an oval of turf the books' size, five hundred feet by a hundred and eighty,
and round it **sixteen slender towers draped from top to bottom in checked cloth** of the houses' colors --
the two at the middles of the long sides the staff's, black and white, the rest the four houses in turn --
each with a box of spectators at its top under a pointed roof, and a long pennant flying from a pole over
that.  **Stands** of six rows of benches fill the gaps between the towers, stepping up from behind a dark
barrier of boards three and a half meters high, and the school sits in them, dark-robed with scarves of the
houses' colors, half a meter apart: laid along the ring as a
[field](advanced-surfaces.md#laying-a-field-along-a-path) and dropped onto the benches, so each kind of
spectator is one shape built once.  At each end stand **three gold hoops** on gold
poles, the middle one fifty feet up and the others forty.

**Where it stands.**  The films moved the pitch about the grounds from one to the next; here it is on the
flat shelf across the bay east of the castle, ten meters under the courtyards, its long axis beside the bay's
shore -- the castle seen across the water over the stands from it, as the first film sees it over the towers.
The shelf is cut level twelve meters past the stands all round and eased back into the hills over twenty-two
more, in `HogwartsLand` itself, so the grounds, the paths and anything a scene drops onto them agree with it;
past that the ground is exactly as it was.  `HogwartsQuidditchPitch(wind)` builds it in its own frame, its
middle on the origin, its turf on `y = 0` and its length along X, and `Hogwarts` stands it at
`HogwartsPitch`, turned `HogwartsPitchTurn` (-130) about Y: a scene laying out a game builds it in that frame
and carries it the same way.

`HogwartsQuidditchPlayer(house, variant)` is a player on a broom: one Gryffindor, two Slytherin, three
Ravenclaw, four Hufflepuff, in that house's robes over pale breeches and boots, `variant` setting how far
forward they lean and their hair.  The broom runs along +X with its handle on the origin where they sit, up
is +Y, and it is about two meters from bristles to tip.  `gallery/Local/showcase/hogwarts-quidditch-match.igl`
flies a game over the pitch, looking from sixteen meters up past the hoops to the castle: lower, and the
stands across the pitch hide the crag.

#### Rome

The Colosseum, twice over: complete, as Titus opened it in AD 80, and as it stands today, with its square round it
and the Arch of Constantine in front.  And [the Pantheon](#the-pantheon), twice over as well.

```
import 'rome' { Colosseum }

object Colosseum()
```

| | |
| --- | --- |
| `Colosseum` | The Flavian Amphitheater whole: the facade's four storeys, the corridors behind it, the marble seats, the wooden ones above them and their colonnade, the podium, and the works under the arena. |
| `ColosseumToday` | The same building as it stands now, inside and out: the outer ring gone from the whole south side, the two brick buttresses, what is left of the seats, the works open to the sky and the new floor over the arena's east end. |
| `ColosseumSquare` | What stands round it today: the paved square, the Arch, the footing of the Meta Sudans, the platform of the Temple of Venus and Roma, the dig of the gladiators' school, the roads and what is on them, the people, and the hills with their parks and houses. |
| `ColosseumVisitors` | The people inside it today, on the walkway, with its rail, and round the arena's edge. |
| `ColosseumCrowd` | The spectators of AD 80, in about nine places of every ten. |
| `ColosseumGames` | What they came for: four pairs of gladiators with their referees, the trumpeters, the senators on the podium, and the emperor in his box. |
| `ColosseumFloodlights` | The lamps it is lit with by night. |
| `ArchOfConstantine` | The Arch on its own, about its own middle, its feet on `y = 0` and its faces toward `-Z` and `+Z`. |

**It is written in meters, about the middle of the arena**, with `+Y` up, **`+X` along the long axis toward its
east end and `+Z` toward the north side**, the side that still stands to its full height.  The long axis runs 110
degrees east of north, so the compass is turned twenty degrees from the axes.  `y = 0` is the floor of the
corridors and of the arena; the pavement outside lies 0.40 below it.  The building is 188.6 by 156.3 and 49.6 high,
and its arena 79.3 by 45.5.

**Everything but the Arch is already in its place.**  The two buildings are drawn to one plan, and the rest is set
out round it, so a scene names what it wants and moves nothing:

```
import 'rome' { ColosseumToday, ColosseumSquare, ColosseumVisitors }

object ColosseumToday()
object ColosseumVisitors()
object ColosseumSquare()
```

Three numbers and a word, all of them optional:

- **`Colosseum(dressed, awning)`.**  `dressed` 1 makes it ready for the games: a statue in every arch of the
  second and third storeys, gilded shields on the attic, the 240 masts with the awning's ropes, and sand over the
  arena.  At 0, the default, the arena's floor is off and the works under it lie open.  `awning` draws the linen in
  from the masts, 0 furled and 1 over all the seats, leaving the arena to the sky; it needs `dressed`.
- **`ColosseumSquare(season)`.**  The season its trees are in, `'summer'` unless said.  The ground does not
  change with it.

`ColosseumSquare` brings its own ground, land 2.4 km across, and holds the Arch already.  Without it the building
stands on nothing.  A `plane` at `y = -0.4` will do under `Colosseum(1)`, but under either of the others it would
lie across the works beneath the arena.

##### Where its measures come from

**The plan is the survey's.**  Camillo Trevisan fitted the Sapienza University of Rome's survey with ovals of eight
arcs ("Sullo schema geometrico costruttivo degli anfiteatri romani", *Disegnare idee immagini* 18/19, 2000), and
every ring of the building comes out the same oval, drawn in by so much.  Here some of the arcs are moved by a few
Roman feet, so that every one joins the next on a pier: the eighty bays then stand an equal 6.787 m apart, and each
bay on an arc is the one beside it turned about the arc's center.

**The heights and the orders are Antoine Desgodetz's**, who measured the building in 1676 for
[*Les edifices antiques de Rome*](https://archive.org/details/gri_33125012870172) (1682).  His 50.7 m is taken from
the foot of the plinth under the columns, 1.04 m below the floor of the corridors, so here the top is 49.6 over
that floor and 50.0 over the pavement; other books give 48 to 50.  His measures through the walls agree with the
modern survey to a centimeter, so his heights are followed too.  The upper floors, the seats and the colonnade are
from Taylor and Cresy's [*Architectural Antiquities of Rome*](https://archive.org/details/gri_33125015059856)
(volume 2, 1822), and the works under the arena from plate 29 of Lanciani's
[*Forma Urbis Romae*](https://commons.wikimedia.org/wiki/File:Rodolfo_Lanciani_-_Forma_Urbis_Romae_-_Tavola_29.jpg)
(1901).  The Arch is Desgodetz's as well.  None of these is reproduced here.

**What is guessed, and what is missing**, of AD 80:

- How the awning hung is not known, only where its masts stood.  Here it is a sheet sagging from the top of the
  attic to a ring of rope over the edge of the arena.
- The works under the arena are Lanciani's plan of them, as later centuries left them, not as they were in AD 80.
- The porch before the north entrance, the numerals carved over the arches and the painted stucco indoors are not
  built.

##### The ruin, bay by bay

What stands today was read from photographs taken from the air in September 2021, through cameras fitted to the
plan above: for each of the eighty bays, how high its walls stand, how much is left of the concrete its seats lay
on, and where there is still a window, an arch or a block of the podium.  The photographs are
[Kasa Fue's](https://commons.wikimedia.org/wiki/File:Rom_Colosseum_Sept_2021_3.jpg), with
[one by Aeroshot.it](https://commons.wikimedia.org/wiki/File:Foto_aerea_del_Colosseo.jpg) (all CC BY-SA 4.0) and
one of the east buttress by Paolo Villa (CC BY 4.0), on Wikimedia Commons.  None of them is reproduced here.

The outer ring stands from arch XXIII to arch LIV.  Stern's buttress of 1807 holds its east end, a raking wall of
brick with two arches of every storey bricked up behind it; Valadier's of 1826 holds the west end by carrying the
arches on in brick, three on the ground, two over them and one over those.  Round the south, where both outer rings
are gone, a stone block marks each pier that stood there, in the travertine paving
[opened in 2026](https://www.asce.org/publications-and-news/civil-engineering-source/article/2026/06/10/ancient-colosseum-in-rome-receives-modern-restoration-returning-it-to-original-layout).

The wear is drawn at random for each bay: the stains, the holes the Middle Ages dug for the iron clamps, the broken
tops of the walls.  So the outlines can be held against a photograph, and the stones cannot.

##### The square

The Arch, the footing of the Meta Sudans and the outline of the gladiators' school, the Ludus Magnus, stand where
[OpenStreetMap](https://www.openstreetmap.org/copyright) has them (© OpenStreetMap contributors).  The paving, the
lawns and the roads were carried down onto the ground from the aerial photographs.  The rest is not measured.  The
school's little arena is laid midway along the south side of its dig, since only the outline is mapped; the hills
are only roughly the right heights; and the city's houses are of the kind that stand there, built by
[rules](advanced-surfaces.md#shape-grammar), not the very ones.

##### By night

`ColosseumFloodlights` is laid out after
[ACEA's scheme of 2019](https://www.acea.it/comunicati-stampa/2019/04/acea-rinnovato-l-impianto-di-illuminazione-nuova-luce-per-il-colosseo):
warm lamps hidden on the floors inside the arches of every storey, and floods on the pavement thrown up the walls.
It is 292 lamps, from 2200 to 3000 K, each fading with its distance, enough that the renderer
[samples them](lights.md#many-lights) rather than asking every one at every point.  Give the scene two things:

```
context {
    white balance 3700          // toward the lamps' color, but not all the way
    scale ambient by 0          // nothing lit but by the lamps
}
```

##### What it costs

`gallery/Local/showcase/the-colosseum-from-the-air.igl` takes twenty to thirty minutes at 1920 x 1080 and
`the-colosseum-by-night.igl` about fifty.  **From a distance its masonry is all detail finer than a pixel**, so
adaptive antialiasing subdivides nearly everywhere, and going deeper buys little.  Held against sixteen rays a
pixel, `antialiasing depth 1` with `antialiasing threshold 0.5` was 3% further off than depth 2 with 0.15, and took
three quarters of the time.

The other two are `gallery/Local/showcase/inside-the-colosseum.igl`, from the walkway at the west end, which takes
an hour and twenty minutes, and `games-day-at-the-colosseum.igl`, from the seats in AD 80, two and a half hours.
Both ask for [`diffuse bounces`](context.md#bounced-light): part of the bowl is in shadow, and under the awning
nearly all of it, and much of what lights the shade is the stone and the sand in the sun.

##### The Pantheon

The Pantheon is here twice too, on one plan: as Hadrian finished it, about AD 126, gilded and white in its
colonnaded court, and as it stands today in the Piazza della Rotonda, bare brick outside and a church within.

```
import 'rome' { PantheonToday, PantheonSquare }

object PantheonToday()
object PantheonSquare()
```

| | |
| --- | --- |
| `Pantheon` | The building about AD 126, inside and out: stucco and marble over the brick, gilded bronze on the dome, the porch and its bronze trusses, the attic inside as it was first built. |
| `PantheonToday` | The building as it stands: bare brick and lead, the attic of the 1750s with the two bays put back as they were, wooden trusses, the clamp holes in the gable. |
| `PantheonEye` | The way in for the sky's light, for a scene seen from inside. |
| `PantheonGods` | Statues for the shrines and recesses of `Pantheon`. |
| `PantheonChurch` | What stands inside `PantheonToday`: the high altar and its stalls, altars and pictures, the tombs of the two kings and of Raphael, the benches. |
| `PantheonForecourt` | The court of AD 126: its paving, the steps up to the porch, the colonnades down either side and the statues along them. |
| `PantheonRomans` | People in the court and on the steps, a hundred and thirty unless another number is said. |
| `PantheonSquare` | The Piazza della Rotonda: the paving, the fountain and its obelisk, the houses and the cafes. |
| `PantheonSquareLights` | The lamps the square and the porch are lit with after dark. |

**It is written in meters, about the middle of the room, on its floor**, with `+Y` up and `+Z` toward the door, the
porch and the square, which is 3.4 degrees west of north; `+X` is east.  Everything is already in its place, so a
scene moves nothing.  The room is 43.4 across, between walls 6.3 thick, and the edge of the eye 45.1 up.

The numbers they take, all optional:

- **`Pantheon(ajar, open)` and `PantheonToday(ajar, open)`.**  `ajar` is how many degrees the bronze doors stand
  open, 78 unless said.  `open` 1 leaves away everything west of the building's axis but the floor, so that it shows
  how it is made: the rooms hidden in the wall, the rings stepped over the dome, the concrete whose stone grows lighter
  as it rises.
- **`PantheonSquare(night, running)`.**  `night` 1 lights the windows, the shops and the lanterns' glass; the light
  they throw is `PantheonSquareLights`.  `running` 0 turns the fountain off.

**The room is lit by its eye**, nine meters across, and by nothing else.  A scene inside wants three things for it:

```
context { diffuse bounces 2  diffuse samples 8  denoise }

import 'rome' { PantheonToday, PantheonChurch, PantheonEye }

camera { location [17, 1.75, 8.6]  look at [-3.4, 13.4, -0.4]  field of view 92  exposure 5.3 }
background physical sky { sun elevation 57  sun azimuth 63  turbidity 3  brightness 3 }
sky light { samples 8 }

object PantheonToday(4)
object PantheonChurch()
object PantheonEye()
```

- [`diffuse bounces`](context.md#bounced-light), since all but the sun's own disc is lit by what that disc throws
  back.
- Some [`exposure`](cameras.md#exposure) to see it by.
- **`PantheonEye`**, a clear sheet across the eye marked [`portal`](surfaces.md#portal), so that a sky light looks
  into the room through it.  Leave it out of a scene seen from outside: every place below the eye would spend three
  in four of its looks at the sky on a hole it cannot see through, and come out speckled.

A [physical sky](pigments-and-patterns.md#a-physical-sky) puts the sun's disc on the wall by itself.  Its azimuth is
told from -Z, which here is the back of the building, 3.4 degrees east of south.  At noon on April 21 the sun stands
59.9 degrees up, and its disc falls in the doorway.

##### Where the Pantheon's measures come from

**The heights, the walls and the orders are Desgodetz's** again, from the Pantheon's plates in [*Les edifices
antiques de Rome*](https://archive.org/details/gri_33125012870172) (1682), at 0.32484 m to the Paris foot; what he
drew but wrote no figure on was scaled off the plate.  **The dome is a modern survey's**, the [laser
scan](https://isprs-archives.copernicus.org/articles/XL-5-W4/291/2015/) published by Aliberti, Canciani and Alonso
Rodriguez in 2015: its sphere, the rows of its coffers and the slope of the wall round the eye.  **The first attic
is laid out as Desgodetz drew it**, before it was taken down, in the marbles of the stretch put back in the 1930s,
to the right of the apse, which both versions therefore have.  The square's houses, fountain and obelisk stand where
[OpenStreetMap](https://www.openstreetmap.org/) has them.  None of these is reproduced here.

**What is guessed, and what is missing:**

- Which of the columns before the recesses are giallo antico and which pavonazzetto.
- The width and the length of the forecourt.  Its paving, 1.30 below the porch's floor, and the yellow steps at
  either end are from the published descriptions; 62 between its colonnades and 140 long are not, nor
  is the colonnade across its far end.
- What the first attic had over the crowns of the two great arches, where the plate is lost in the fold of the book.
- Which god stood where, and what filled the gable: the eagle in its wreath is the usual reading of the holes its
  clamps left.
- The altars' pictures, the houses' windows and the shops are of the right kind, not copies of what is there.
- Everything past the square and the court: neither has a city round it.

##### What the Pantheon costs

The two scenes outside it are quick at 1920 x 1080: `gallery/Local/showcase/the-pantheon-at-dusk.igl`, the square
after sunset, takes ten and a half minutes, and `hadrians-pantheon.igl`, the court about AD 126, not quite fifteen.
The two inside it are not: `the-pantheon-sunbeam.igl` takes an hour at 1200 x 1500, and `the-pantheon-april-21.igl`,
the noon sun in the doorway, an hour and twenty-five minutes at 1920 x 1080.  **Everything outside the sun's disc is
lit by what the disc throws back and by the little sky in the eye**, and a place finds both only by looking about it,
so the light comes out grainy.  Both scenes therefore ask for `antialiasing depth 0`, five looks at each pixel and no
more, since [depth is for edges, not for grain](context.md#anti-aliasing), and leave the grain to
[`denoise`](context.md#denoising).

#### Athens

The Parthenon, twice over: as it was finished in the 430s BC, painted, tiled in marble and with all its sculpture, and
as it stands today.  With it come the statue of Athena that stood inside, the rock round the temple in both times, and
the whole Acropolis as it shows from the hills to the south-west.

```
import 'athens' { Parthenon }

object Parthenon()
```

| | |
| --- | --- |
| `Parthenon` | The temple new, outside and in: the columns, the painted triglyphs and moldings, the metopes, the frieze, both gables with their gods, the marble tiles, the coffered ceilings of the porches and the bronze doors.  `open` 0 shuts the eastern ones. |
| `ParthenonToday` | The ruin, column by column and block by block as it stood in 2026: the gap in the south side, the new marble on the north, the western gable with its two mended slabs. |
| `ParthenonRoom` | What stood in the great room: two stories of columns, the ceiling, the pool, and Athena on her base. |
| `AthenaParthenos` | Athena by herself, in gold and ivory, facing `+Z` with her feet on `y = 0`. |
| `ParthenonDaylight` | The way in for the sky's light, for a scene seen from inside the great room. |
| `AcropolisToday` | The top of the rock about the temple as it is now: the ground, the blocks laid out along the north, ropes, benches, and people looking. |
| `AcropolisFestival` | The same ground on the great day of the Panathenaia: the procession along the north side, those looking on, and the offerings that stood about. |
| `AcropolisGround` | The ground alone. |
| `Athenian(v, walks)` | Someone of the city in the 430s BC, on the origin, facing `+Z`; every `v` is someone else, and `walks` 1 has them walking. |
| `AthensVisitor(v, does)` | Someone on a day out in our own time: standing, walking (1) or taking a photograph (2). |
| `AcropolisSlopes` | The whole hill, its crags, trees and scrub, with the hill of Philopappos it is seen from. |
| `AcropolisBuildings` | What else stands there now: the walls, the gateway, the temple of Victory, the Erechtheion, the hall of Herodes Atticus and the stoa of Eumenes. |
| `AthensCity` | The city behind it at nightfall, with Lycabettus. |
| `AcropolisFloodlights` | The lamps the rock and its temples are lit with after dark. |
| `MountHymettus(c)`, `MountPenteli(c)` | The ridges to the east and the north-east, each in the color `c` that distance gives it. |

**It is written in meters, about the middle of the temple**, with `+Y` up, **`+X` along it toward its east end**, which
is its front, and `+Z` toward its north side.  `y = 0` is the edge of its floor at the corners; the floor rises from
there toward the middle, 7 centimeters along the ends and 11 along the sides.  The temple is 69.5 by 30.9 on its upper
step.  **Everything but Athena and the people is already in its place**, so a scene names what it wants and moves
nothing.

```
context { angles are degrees }

import 'athens' { ParthenonToday, AcropolisToday, MountHymettus }

camera { location [-78, -4.6, 40]  look at [-15, 6, 0]  field of view 66 }
distant light { direction [0.8, -0.35, 0.5] }

object ParthenonToday()
object AcropolisToday()
object MountHymettus([0.34, 0.33, 0.36])
```

**The two temples stand on one plan**, so the same camera serves both: `Parthenon()` and `AcropolisFestival()` in place
of the first two put the scene back twenty-four and a half centuries.

##### Inside the Parthenon

The great room had no light but its doorway's and that of two windows beside it.  A scene inside wants what
[the Pantheon's](#the-pantheon) does: [`diffuse bounces`](context.md#bounced-light), some
[`exposure`](cameras.md#exposure), and `ParthenonDaylight`, which marks the doorway and the windows as
[portals](surfaces.md#portal).  Leave that last one out of a scene seen from outside.

```
context { angles are degrees  diffuse bounces 2  diffuse samples 3  denoise  white balance 4600 }

import 'athens' { Parthenon, ParthenonRoom, ParthenonDaylight }

camera { location [20.6, 2.55, 0.9]  look at [2.8, 6.35, -0.15]  field of view 66  exposure 7.2 }
background physical sky { sun elevation 0.3  sun azimuth 91  turbidity 2.6  brightness 3 }
sky light { samples 4 }

object Parthenon()
object ParthenonRoom()
object ParthenonDaylight()
```

A [physical sky](pigments-and-patterns.md#a-physical-sky)'s azimuth is told from `-Z`, which here is the temple's south
side, so 90 is straight in at the doors.  **The lower the sun, the higher up her it reaches.**  The beam over the front
columns stands thirty meters before her and only 90 centimeters higher than her eyes, so the sun finds her face only
from less than about a degree and three quarters up.  That is the temple by itself: Mount Hymettus stands to the east,
and how high the sun was when it cleared the ridge is not worked out here.

##### Where the Parthenon's measures come from

**The plan, the heights, the columns' profile and the curves are Penrose's**, from [*An Investigation of the Principles of
Athenian Architecture*](https://archive.org/details/penrose1888) (1888), and so is the plan of the rock and its
walls.  **The gables are restored as Olga Palagia restores them**, from Jacques Carrey's drawing of 1674 and what
survives.  **Athena follows the Varvakeion statuette**, a Roman copy a meter high, and Pausanias.  **The paint is what
has been found**: Penrose's plates for the moldings, and the analyses of [2022](https://www.mdpi.com/2571-9408/5/2/42)
and [2023](https://www.cambridge.org/core/product/9D7277925E339AC98642081CBAAD8794/core-reader), which found Egyptian blue, a purple and a green on the sculpture and
patterns on the clothes.  **The ruin is as photographs show it** after its western gable was finished in June 2026.
None of these is reproduced here.

**What is guessed, and what is missing:**

- The carving is ours.  The 92 metopes are five fights repeated, and the 160 meters of the frieze five groups; the gods
  in the gables stand and sit as the drawing has them, but no figure is a copy.
- Six of the figures between the middle and the ends of the eastern gable, and the middle itself, which was lost before
  anyone drew it.
- The metopes' red ground all the way round, the colors of skin and hair, and most of the dyes.
- The gilded flower on the ridge and the winged Victories at the corners, in their form.
- The size of the pool and the height of the two windows; and the column under Athena's right hand, which the statuette
  has and not everyone allows her.
- The levels of the ground, estimated from photographs, and the shape of each break in the ruin.
- The four columns of the west room are not built, as its doors stay shut.
- The buildings round it are only as good as the view from the south-west needs, and the hall of Herodes Atticus and the
  stoa of Eumenes are not placed from a plan.  Nothing stands on the rock in the 430s BC but the temple and its
  offerings: the great bronze Athena is missing, and so is the altar.

##### What the Parthenon costs

The two scenes from inside the gateway are the quick ones at 1920 x 1080: `gallery/Local/showcase/the-parthenon-today.igl`
takes a little over five minutes, and `the-parthenon-at-the-festival.igl`, the same view with the temple new and the
procession going by, a little over seven.  `the-acropolis-at-dusk.igl`, the whole rock from the hill of Philopappos, takes
seven and a half, with every tree on its slopes a clump of balls rather than one of the
[trees library's](#trees), since from half a kilometer nothing more of it shows.  `athena-in-the-parthenon.igl` takes a
little over seventeen at 1200 x 1500.  Like the Pantheon's inside it is lit by what the sun's patch throws back, so it
asks for `antialiasing depth 0` and [`denoise`](context.md#denoising) for
[the same reason](#what-the-pantheon-costs).

#### New York

The Empire State Building, twice over: as it opened on May 1, 1931, its stone new and its mast bare, and as it stands
today, with its antenna and its lights.  With it come its lobby, its open deck on the 86th floor, its steel going up in
1930, Fifth Avenue before its doors, and the people, cars and airship of 1931.  The [Chrysler
Building](#the-chrysler-building) is here as well.

```
import 'new-york' { EmpireState }

object EmpireState()
```

| | |
| --- | --- |
| `EmpireState(today, lit, glow, tone)` | The building.  `today` 1 is how it stands now, 0 (unless said) how it opened; `lit` from 0 to 1 is how many of its windows are lit; `glow` how strongly its crown is, in the color `tone`. |
| `EmpireStateLights(tone, share)` | The floodlights on its upper stories after dark, `share` as strong. |
| `EmpireStateDeck(on)` | What stands on the open deck today, for a scene looking from it: the paving, the parapet and its fence, the telescopes, the heaters (`on` 0 puts them out). |
| `EmpireStateLobby(day)` | The hall behind the Fifth Avenue doors, by itself: see [below](#inside-the-empire-state-building). |
| `EmpireStateLobbyLights(share)` | The lamps in its ceiling. |
| `EmpireStateRelief` | The aluminum relief from the lobby's end wall by itself. |
| `EmpireStateRising(stone, steel)` | The building under construction, its limestone up to one floor and its steel to another: 48 and 66 unless said. |
| `EmpireStateGang(steel)` | Twenty-four ironworkers on that top floor of steel. |
| `FifthAvenue` | The avenue before the doors in 1931: the roadway, the walks and the curbs. |
| `SedanOf1931(body, trim, taxi)` | A closed car of about that year in two colors, `taxi` 1 a cab; along `+X`, on `y = 0`. |
| `FifthAvenueCoach(v)` | A double-decked coach of the Fifth Avenue Coach Company. |
| `FifthAvenueLamp`, `FifthAvenueSignal` | The avenue's twin lamp, and its bronze traffic signal with Mercury on top. |
| `NewYorker(v, does)` | Someone of 1931, on the origin, facing `+Z`; every `v` is someone else, standing, walking (1) or looking up (2). |
| `Ironworker(v, does)` | One of the gang: standing, walking (1), sitting (2, the seat at `y = 0`), hauling (3) or signaling (4). |
| `LosAngelesAirship` | The Navy's airship *Los Angeles*, her middle on the origin and her bow toward `+X`. |

**It is written in meters, about the middle of the tower**, with `+Y` up, **`+X` toward Fifth Avenue** and **`+Z`
uptown**.  `y = 0` is the avenue's sidewalk at the main door.  The building is 129.7 by 60.2 at its foot; the mast's top
is 381.8 up, and the antenna's tip 443.2.  Everything named for the building is already in its place, and so is
`FifthAvenue`; the people, the cars, the lamps and the airship are for a scene to stand where it likes.

Manhattan's streets are turned 29 degrees from true north.  A [physical sky](pigments-and-patterns.md#a-physical-sky)'s
azimuth is told from `-Z`, so **a sun at `b` degrees east of true north is at `209 - b`**: rising in the east at the
equinox it stands at 119, at noon at 29, and setting in the west at -61.

```
context { angles are degrees  white balance 6500 }

import 'new-york' { EmpireState, FifthAvenue, SedanOf1931, NewYorker }

camera { location [93.2, 1.65, -13]  look at [64.8, 24.5, 1.5]  field of view 96 }
background physical sky { sun elevation 52  sun azimuth 65  turbidity 2.6  brightness 2.6 }
sky light { samples 4 }

object EmpireState()
object FifthAvenue()
object SedanOf1931([0.62, 0.36, 0.03], [0.03, 0.03, 0.03], 1) { rotate Y -90  translate [77.4, -0.16, 3.4] }
object NewYorker(525, 2) { rotate Y -82  translate [89.6, 0, -8.8] }
```

##### Inside the Empire State Building

`EmpireStateLobby` stands by itself, not in the building: the foot of its relief's wall is at the origin, and the hall
runs 27.4 meters along `+X` to the doors, 7.3 wide and 11.6 high.  It is lit by its ceiling, so a scene inside it wants
[`diffuse bounces`](context.md#bounced-light), and the marble wants a warmer picture than its lamps give by themselves.
`day` is how bright it is outside its windows.

```
context { angles are degrees  diffuse bounces 1  diffuse samples 2  denoise  white balance 4800 }

import 'new-york' { EmpireStateLobby, EmpireStateLobbyLights }

camera { location [23.5, 1.62, 0.35]  look at [0, 5.35, 0]  field of view 60  exposure 1.35 }

object EmpireStateLobby()
object EmpireStateLobbyLights()
```

##### Where the Empire State Building's measures come from

**The floors, the columns, the setbacks and the mast are its makers' own**, from the series Shreve, Lamb & Harmon and
their engineers wrote for *The Architectural Forum*, from [June 1930](https://usmodernist.org/AF/AF-1930-06.pdf) to
[July 1931](https://usmodernist.org/AF/AF-1931-07.pdf); the plans, the entrances and the lobby are in the Landmarks
Preservation Commission's reports on [its outside](https://s-media.nyc.gov/agencies/lpc/lp/2000.pdf) and
[its lobby](https://s-media.nyc.gov/agencies/lpc/lp/2001.pdf).  What stands there today is as photographs show it.  The
airship is as long and as wide as
[NavSource](https://www.navsource.net/archives/02/99/029903.htm) gives her.  None of these is reproduced here.

**What is guessed, and what is missing:**

- The color of the bare steel, where the derricks stood on it, and how far the stone was behind the steel on any one day.
- The figures in the lobby's relief and the wording on its map are simplified, and so are the carvings over the entrance.
- The side streets' doors are built only as far as they show from the avenue, and no floor above the lobby has rooms.
- The cars are of no one make, and the airship's hull is drawn with 24 sides.

**No airship ever moored there.**  A few tries in 1931 [failed, mostly for the wind](https://blog.mcny.org/2011/07/27/doomed-dirigible-dock),
and the news picture of the *Los Angeles* at the mast, sent out in 1930, shows
[something that never happened](https://www.metmuseum.org/art/collection/search/294832).  So does the showcase's.

##### What the Empire State Building costs

Four of the showcase's scenes are 1920 x 1080 and look out over the city, so a good part of each is the
[Manhattan](#manhattan) library's.  `gallery/Local/showcase/the-steel-going-up.igl` takes a little under seven minutes,
`an-airship-at-the-mast.igl` about twelve, `midtown-in-1931.igl` a little over twelve, and `midtown-at-blue-hour.igl`,
the same view tonight, fourteen.  The other three are 1200 x 1500: `looking-up-from-fifth-avenue.igl` takes nine,
`the-empire-state-lobby.igl` fifty and `the-86th-floor-at-sunset.igl` thirty-nine.

The windows of a whole city are finer than a pixel, and antialiasing looks again wherever one shows, so all but the
lobby ask for `antialiasing depth 1`.  The lobby is lit by what its marble throws back, and asks for
`antialiasing depth 0` and [`denoise`](context.md#denoising) for [the same reason](#what-the-pantheon-costs) as the
Pantheon's inside.

##### The Chrysler Building

The Chrysler Building, as it opened on May 27, 1930, at the same 1,046 feet it has now: the white and gray brick, the
steel arches of its crown, the eagles, the radiator caps, and the granite portals on three streets.  With it come its
lobby, the observatory that was on the 71st floor, its unfinished top on the day its spire went up in 1929, and
Lexington Avenue before its doors.

```
import 'new-york' { ChryslerBuilding }

object ChryslerBuilding()
```

| | |
| --- | --- |
| `ChryslerBuilding(lit, glow, tone)` | The building.  `lit` from 0 to 1 is how many of its windows are lit; `glow` how strongly the triangles of its crown are, in the color `tone`. |
| `ChryslerLights(tone, share)` | What those triangles throw on the steel about them after dark, `share` as strong; placed as the building is. |
| `ChryslerPlace` | Where it goes in the city: a vector to `translate` it by. |
| `ChryslerRising(spire)` | Its top in October 1929, over the finished floors: the arches bare, in a tangle of pipe, and the spire coming up through them, from 0, its foot on the 65th floor, to 1, in its place. |
| `ChryslerGang(spire)` | The ten men with it, on the platform and on the spire. |
| `ChryslerLobby(glow, hour, minute)` | The hall behind the three doors, by itself: see [below](#inside-the-chrysler-building). |
| `ChryslerLobbyLights(share)` | What the onyx throws into it, `share` as bright. |
| `ChryslerObservatory(glow)` | The gallery on the 71st floor, by itself. |
| `ChryslerEagle`, `ChryslerRadiatorCap`, `ChryslerPineapple` | One of the steel eagles of the 61st floor, one of the radiator caps of the 31st, and one of the ornaments at the corners of the 24th, each by itself and in feet. |
| `PhotographerOf1931(v)` | A photographer of 1931, down on one knee with a reflex camera, facing `+Z`. |
| `LexingtonAvenue` | The avenue before its doors and the end of 42nd Street: roadways, walks and curbs. |

**It is written in meters, about the middle of its own tower**, with `+Y` up and `y = 0` the sidewalk of Lexington
Avenue, which runs along its `-X` side; 42nd Street is along `-Z` and 43rd along `+Z`.  That is the city's frame,
moved: `translate ChryslerPlace` stands it where it belongs among the [Empire State Building](#new-york) and
[Manhattan](#manhattan).  The city has a plain Chrysler Building of its own for scenes that look at something else, so
tell it to leave the lot empty with its fourth number:

```
context { angles are degrees  white balance 5900 }

import 'new-york' { ChryslerBuilding, ChryslerPlace, EmpireState }
import 'manhattan' { Manhattan }

camera { location [738, 283, 1015]  look at [530, 231, 640]  field of view 46 }
background physical sky { sun elevation 32  sun azimuth 125  turbidity 2.2  brightness 2.5 }
sky light { samples 4 }

object ChryslerBuilding() { translate ChryslerPlace }
object EmpireState()
object Manhattan(0, 0, 1, 0)

plane { translate Y -15.24  material { pigment [0.03, 0.05, 0.06]  specular 0  fresnel reflective 0.02 } }
```

**The crown's lights belong to the present.**  Its architect meant it to be lit, but his scheme was not carried out in
full until 1981, so leave `glow` at 0 for any year before that.

##### Inside the Chrysler Building

`ChryslerLobby` and `ChryslerObservatory` each stand by themselves, not in the building.  The lobby is where the building
would have it, the doors on Lexington Avenue 25 meters along `-X`; the observatory's floor is at `y = 0` and its middle
over the origin, and it was 238.7 meters above the avenue.  Both are lit by lamps behind glass or stone, so a scene
inside them wants [`diffuse bounces`](context.md#bounced-light):

```
context { angles are degrees  diffuse bounces 1  diffuse samples 2  denoise  white balance 4300 }

import 'new-york' { ChryslerLobby, ChryslerLobbyLights }

camera { location [-19.6, 1.6, 1]  look at [-7, 3, -3.1]  field of view 62  exposure 0.1 }

object ChryslerLobby(0.55)
object ChryslerLobbyLights(0.85)
```

The numerals over the booth are `hour` and `minute`, written as the clock shows them: `'12'` and `'05'` unless said.

##### Where the Chrysler Building's measures come from

**Its outline at every setback is New York City's own survey**, the 3-D building model of 2014 the
[Manhattan](#manhattan) library is made from.  The floors, the brickwork, the steel, the portals and the lobby are from
the plans, drawings and photographs in [*The Architectural Forum*, October
1930](https://usmodernist.org/AF/AF-1930-10.pdf), and [*The American Architect*,
September 1930](https://usmodernist.org/AMAR/AMAR-1930-09.pdf), and from the Landmarks
Preservation Commission's reports on [its outside](https://s-media.nyc.gov/agencies/lpc/lp/0992.pdf) and
[its lobby](https://s-media.nyc.gov/agencies/lpc/lp/0996.pdf).  The observatory, and the building's top in October 1929,
are from the photographs the [Skyscraper Museum](https://old.skyscraper.org/EXHIBITIONS/TEN_TOPS/chrysler.php) shows.
None of these is reproduced here.

**What is guessed, and what is missing:**

- **The observatory's colors.**  Every photograph of it is in black and white, and what is written of it says only that
  there were stars and golden rays.  The blue of its walls, and the browns of its floor and furniture, are made up.
- **The painting on the lobby's ceiling** is a sketch of Edward Trumbull's.  Its three bands, the Atlas over the booth,
  the men at work, the airplanes and the building itself are where his are, but the figures are no copies of his.
- The lobby's two curved stairs, the insides of its elevators, and the shops along the street are left out, and no floor
  between the lobby and the observatory has rooms.
- How the pipe and planks stood in 1929 on any one day, and who was on them.  The city in the scene of it is that of 1931.
- 42nd Street falls away to the east, and the avenue here is level.

##### What the Chrysler Building costs

Five of its eight scenes in the showcase look out over the city.  `gallery/Local/showcase/two-towers-in-1931.igl` takes
fifteen minutes at 1920 x 1080, `out-on-a-steel-eagle.igl` a little over fifteen, `the-chrysler-crown-at-sunrise.igl`
twenty-nine and `the-chrysler-crown-by-night.igl` forty-eight; `the-spire-goes-up.igl`, at 1200 x 1500, takes a little
over ten.  The other three are 1200 x 1500 too, and follow [bounced light](context.md#bounced-light):
`the-lexington-avenue-entrance.igl` takes thirty-one, `the-chrysler-lobby.igl` fifty-six and
`the-chrysler-observatory.igl` an hour and two.

The steel of its crown is satin, not a mirror, so what it reflects is looked for in several directions at once, and
too few of them leave it speckled: the scene of the spire asks for `reflection samples 16`, where the other four of the
city make do with six or eight.  All eight ask for [`denoise`](context.md#denoising).

#### Manhattan

Manhattan, building by building, as it stands today and as it stood in 1931, for the
[Empire State Building](#new-york) and the [Chrysler Building](#the-chrysler-building) to stand in, or for any scene that wants the real city behind it.

```
import 'manhattan' { Manhattan }

object Manhattan()
```

`Manhattan(today, lit, leaf, chrysler)` is the island from the Battery to Central Park, some 21,700 lots, with the
streets and their traffic, the parks, the piers, the bridges downtown, the Statue of Liberty, and the shores
beyond.  The rest of the island is in [a library of its own](#upper-manhattan), since a scene that looks downtown has
no use for it.  `today` 0 is the city of 1931; `lit` runs from 0 by day to 1 at nightfall, with the windows, the
streets and the bridges alight; `leaf` 0 takes the leaves off the parks for winter; and `chrysler` 0 leaves the
Chrysler Building's lot empty for the `new-york` library's to stand on.  Otherwise the city has a plain one of its
own.

**It is written in meters, about the middle of the Empire State Building's tower**, just as the `new-york` library is,
with `+Z` uptown and `y = 0` the sidewalk of Fifth Avenue at 34th Street.  **The building itself is left out**, so that the
`new-york` library's can stand in the gap, **and so is the water**, since a plane is better left to the scene:

```
context { angles are degrees }

import 'new-york' { EmpireState }
import 'manhattan' { Manhattan }

camera { location [-95, 335, 1190]  look at [-20, 215, 0]  field of view 46 }
background physical sky { sun elevation 34  sun azimuth 112  turbidity 2  brightness 2.5 }
sky light { samples 4 }

object EmpireState()
object Manhattan(0)

plane { translate Y -15.24  material { pigment [0.03, 0.05, 0.06]  specular 0  fresnel reflective 0.02 } }
```

A view this long wants haze: a clear `no shadow` box holding a thin [medium](materials.md#filling-a-surface), as the
showcase's scenes have.

**It is made from the city's own records.**  Every outline, roof height, ground height and year is from New York City's
[Building Footprints](https://data.cityofnewyork.us/City-Government/Building-Footprints/5zhs-2jue); below about 60th
Street the setbacks and sloped roofs are from its
[3-D Building Model](https://data.cityofnewyork.us/City-Government/3-D-Building-Model/tnru-abg2) of 2014; the shore is from
its Borough Boundaries.  New Jersey's shore and the places of the bridges' towers are from OpenStreetMap,
© [OpenStreetMap contributors](https://www.openstreetmap.org/copyright), under the Open Database License, which asks
whoever passes that data on to say so and to keep it open.  The scripts that turn the records into this library and
the next, and where to get the records, are in [generators/new-york-city](../generators/new-york-city/README.md).

**What is made up, by rule:**

- The colors, the windows and which of them are lit, but for the best known buildings.
- The lots of 1931 whose buildings have gone since: filled with buildings of the size their blocks had.  Pennsylvania
  Station, the Singer Building, the City Investing Building, the World's and the elevated railways are put back by hand.
- The year of a building before about 1965 is only roughly known.  A tower built on an old one's lot was found under the
  old one's year, and twenty-five of those are put right; six old landmarks were found under the year of a later
  alteration, the Public Library and the Waldorf-Astoria among them, and are given their own.  There may be others.
- Towers finished since the 3-D model are known only by their lots and heights, and are drawn as slender as such towers are.
- Everything beyond the rivers, which is no more than blocks of about the right height.

**It is large**, six megabytes of outlines, and takes about a quarter of a minute to read before a render begins.

#### Upper Manhattan

The rest of the island, from Central Park to Inwood, with the Bronx, the Palisades and the bridges beyond: what a
scene wants beside [`manhattan`](#manhattan) when it looks uptown.

```
context { angles are degrees }

import 'manhattan' { Manhattan }
import 'upper-manhattan' { UpperManhattan }

camera { location [-95, 900, 900]  look at [-350, 0, 4200]  field of view 60 }
background physical sky { sun elevation 38  sun azimuth 62  turbidity 2.2  brightness 2.5 }
sky light { samples 4 }

object Manhattan()
object UpperManhattan()

plane { translate Y -15.24  material { pigment [0.03, 0.05, 0.06]  specular 0  fresnel reflective 0.02 } }
```

`UpperManhattan(today, lit, leaf)` takes the first three of `Manhattan`'s numbers, and wants the same ones.  It is in the
same frame, already in its place, and leaves the water to the scene as `Manhattan` does.  The two meet along a line from
about 56th Street on the Hudson to 78th on the East River.

| | |
| --- | --- |
| `UpperManhattan(today, lit, leaf)` | All of it: 22,900 lots, the streets, the parks, the bridges and the shores beyond. |
| `CentralPark(today, leaf)` | The park by itself: its ground, its lakes, its meadows and its trees.  `today` 0 has the old reservoir, drained and not yet the Great Lawn. |

**It is made as `manhattan` is**, from the same records: the city's Building Footprints for every outline, height and
year, its 3-D Building Model for the setbacks of 2,300 of the taller buildings, and OpenStreetMap,
© [OpenStreetMap contributors](https://www.openstreetmap.org/copyright), for New Jersey's shore.  Of the Bronx it has the
1,500 buildings over 24 meters tall, standing among blocks of about the right height.

**What is by eye, and what is missing:**

- Central Park's lakes and meadows were drawn by hand beside a map, and its ground is smoothed: no drives, paths, rocks
  or bridges, and its trees stand evenly wherever there is no meadow.
- The lots of 1931 whose buildings have gone since are filled by rule, as downtown.
- The cliff of the Palisades, the towns along its top and the country past the city's line are only roughly where they
  should be.
- Of the bridges there are the Queensboro, Hell Gate and the George Washington, which opened in October 1931.  The
  Triborough, the Whitestone, the Throgs Neck and the bridges over the Harlem River are not there.

**It is four megabytes more to read**, on top of `manhattan`'s six.

#### Paris

Notre-Dame, twice over and on one plan: as it stood about 1350, newly finished and painted, and as it stands today, with
Viollet-le-Duc's spire raised again after the fire of 2019.  With it come its inside, its furniture, the candlelit choir of
the fourteenth century, the oak roof over its vaults, and the square before it in both times.

```
import 'paris' { NotreDame }

object NotreDame()
```

| | |
| --- | --- |
| `NotreDame(today)` | The cathedral from outside, its windows dark.  `today` 0 is about 1350: the first spire, and the three portals of the west front painted and gilded.  Otherwise it has the spire of 1859 with its sixteen copper figures, the sacristy, and the beasts on the towers' gallery. |
| `NotreDameInside(today)` | The same from within: the nave, the crossing, the transept and the choir with their glass in color, and the floor.  It has no roof, towers or furniture, which nobody inside can see. |
| `NotreDameDaylight(share)` | What daylight the windows let in, for a scene inside.  A `share` less than 1 leaves more of the work to the sun. |
| `NotreDameFurnished(lit)` | What stands in it today: the oak chairs, the bronze altar and lectern, the choir's stalls, and the lamps and candles, which are out when `lit` is 0. |
| `NotreDameChoirOf1350(lit)` | The choir about 1350: the altar between its copper pillars, the shrine over it, the painted screen, the hangings, the tombs, and the canons at their desk, all by candlelight. |
| `NotreDameForest` | The oak over the vaults, truss by truss, with its boards, its walkway and the foot of the spire. |
| `NotreDameSquare(visitors)` | The square before the west front today, with so many people on it. |
| `NotreDameSquareOf1350(people)` | The one that was there about 1350: small, crooked, and hemmed in by timbered houses, the Hôtel-Dieu and the church of Saint-Jean-le-Rond. |
| `Stryge` | The best known of the beasts by itself, on the origin and looking along `+Z`. |
| `ParisianOf1350(v)` | Someone of the town about 1350, on the origin, facing `+Z`; fourteen of them, by `v`. |

**It is written in meters, about the middle of the crossing**, with `+Y` up, **`+X` east along the nave** and `+Z` north.
`y = 0` is the nave's floor, the west front stands at `x = -69.4`, and the spire's tip is 96 meters up.  **Everything but
the last two is already in its place**, so a scene names what it wants and moves nothing.  The nave really points 116.4
degrees from north, so a sun whose bearing is known goes at an azimuth of 206.4 less that.

```
context { angles are degrees }

import 'paris' { NotreDame, NotreDameSquareOf1350 }

camera { location [-120.8, 1.75, 0.9]  look at [-69, 31.5, 0.2]  field of view 82 }
background physical sky { sun elevation 34  sun azimuth -56  turbidity 4  brightness 2.8 }
sky light { samples 24  brightness 1.7 }

object NotreDame(0)
object NotreDameSquareOf1350()
```

**The two stand on one plan**, so one camera serves for both.  For today's, the city round it is the
[`central-paris`](#central-paris) library, which is written in the same frame and leaves the cathedral's place empty.

##### Inside Notre-Dame

**A scene inside takes no `sky light`.**  There are scores of windows, and a sky's light looked for through all of them
from every place is slow and grainy.  `NotreDameDaylight` hangs a soft lamp inside each window instead, as bright as
the window's size and glass would make it, and the sky goes behind the glass for its looks and for its sun, which comes
through the glass and takes its color:

```
context { angles are degrees  diffuse bounces 2  diffuse samples 2  denoise  light tree samples 4 split 1.5 }

import 'paris' { NotreDameInside, NotreDameDaylight, NotreDameFurnished }

camera { location [1.6, 1.85, 22.6]  look at [-0.5, 10.6, -23]  field of view 80  exposure 3.6 }
background physical sky { sun elevation 33.5  sun azimuth -1.5  turbidity 2.5  brightness 3 }

object NotreDameInside()
object NotreDameDaylight(0.03)
object NotreDameFurnished(0)
```

That is the south rose at midday in February, and its colors across the floor.  **The daylight has to be turned down for
them to show**: with the whole of it the sun's patch is there, but washed out.  The lamps and candles are out too, as the
polished floor would show them.

The choir of 1350 wants `NotreDameInside(0)` and nothing more, as it brings its own candles.  The forest wants a sun, which
reaches it through the openings on its south side, and a lamp or two.

##### Where its measures come from

**Its plan, heights and moldings are measured from the plates of Lassus and Viollet-le-Duc's *Monographie de Notre-Dame de
Paris*** ([a scan](https://archive.org/details/gri_33125008638955)).  **The choir of 1350, and much else of the history, follows Marcel Aubert's**
[*Notre-Dame de Paris*](https://archive.org/details/lacathdraleno00aube) of 1919, which quotes the inventories.  **The roof's
timbers** are from Frédéric Épaud's papers of [2019](https://hal.science/hal-02944261v1) and
[after](https://hal.science/hal-03176926v1).  Where it all stands, and how high the ground is before it, is from IGN's
survey, as the city's is.  None of these is reproduced here.

**What is guessed, and what is missing:**

- **The carving is ours.**  The kings, the saints, the apostles and the people of the portals are robed figures in the right
  places and of the right sizes, and no more; no figure is a copy.  The same goes for the scenes in the rose windows,
  which are only colors.  The chapels' altars and paintings are not there.
- **The six windows put into the nave's south chapels at the end of 2026** are Claire Tabouret's.  Only their lightness and
  the run of their colors is suggested.
- **The paint of 1350.**  The portals were painted and gilded, but which figure wore which color is made up.
- **The square of 1350** is put together from what has been written of it.  How each house looked is made up.
- The scaffolding round the east end, where the work went on as this was made, is left off.  So are the great organ, the
  towers' bells and stairs, and the crypt.

##### What Notre-Dame costs

Of its eight scenes in the showcase, the four outside take the least.  `gallery/Local/showcase/notre-dame-about-1350.igl`,
at 1200 x 1500 and with no city to read, takes about eighteen minutes; `a-chimera-over-paris.igl`, at 1920 x 1200,
nineteen; `notre-dame-from-the-square.igl`, at 1920 x 1080, twenty-two; and `notre-dame-from-the-seine.igl`, at
1920 x 1280, twenty-seven.

The other four are inside, and follow [bounced light](context.md#bounced-light).  At 1200 x 1500,
`candlelight-in-the-choir.igl` takes twenty-four minutes, `the-south-rose.igl` thirty-eight and
`the-nave-of-notre-dame.igl` forty-seven; `the-oak-forest.igl`, at 1920 x 1080, takes fifty-three.  They ask for
[`denoise`](context.md#denoising) and `antialiasing depth 0`, and the three with the church's windows or its candles in
them for a [light tree](lights.md#many-lights) as well.

#### Central Paris

The middle of Paris, building by building, as it stands today: the islands, the Seine's quays and bridges, and both banks
for two kilometers and more round [Notre-Dame](#paris).

```
import 'central-paris' { CentralParis }

object CentralParis()
```

`CentralParis(lit, season, far)` is some 18,800 buildings with their roofs, dormers and chimneys, the quays and fourteen
bridges, and nearly six thousand trees, each where the city's records have it.  Beyond them stand the Eiffel Tower, the domes
of the left bank, and Montmartre with the Sacré-Cœur.  `lit` runs from 0 by day to 1 at nightfall, `season` is the
[trees library's](#trees), and `far` 0 leaves out what stands more than about six hundred meters off, for a view that has
none of it in sight.

**It is written in meters, in the frame of the `paris` library**, and two things are left for the scene: **the cathedral**,
whose place is empty, and **the river**, which lies at `y = -7.9`:

```
context { angles are degrees }

import 'paris' { NotreDame }
import 'central-paris' { CentralParis }

camera { location [112, 1.6, -117.5]  look at [12, 33, 0]  field of view 62 }
background physical sky { sun elevation 24  sun azimuth -22  turbidity 4  brightness 2.8 }
sky light { samples 24  brightness 1.7 }

object NotreDame()
object CentralParis(0, 'autumn', 0)

plane { translate Y -7.9  material { pigment [0.03, 0.042, 0.026]  specular 0  fresnel reflective 0.03 } }
```

**It is made from public records.**  Every outline, the height of every wall, and what each roof is laid with are from
IGN's [BD TOPO](https://geoservices.ign.fr/bdtopo), and the roofs' ridges, the quays and the height of each tree from its
[LiDAR HD](https://geoservices.ign.fr/lidarhd), both under the
[Licence Ouverte 2.0](https://www.etalab.gouv.fr/licence-ouverte-open-licence/).  The trees are the City of Paris's
[Les arbres](https://opendata.paris.fr/explore/dataset/les-arbres/), and the bridges are from OpenStreetMap,
© [OpenStreetMap contributors](https://www.openstreetmap.org/copyright), both under the Open Database License, which asks
whoever passes that data on to say so and to keep it open.  The scripts that turn the records into this library, and where
to get the records, are in [generators/paris](../generators/paris/README.md).

**What is made up, by rule:**

- The colors, the windows and which of them are lit, the dormers and the chimneys.
- The shape of most roofs: the records give a wall's head and the lidar a ridge, and what lies between is drawn as such
  roofs are.
- The bridges' arches, each of the right number, and the street furniture, of which there is none.
- Everything past the records, which is no more than patches of roofs, and the landmarks over them.

**It is large**, nearly eight megabytes of outlines, and takes about a quarter of a minute to read before a render begins.

#### Instruments

```
import 'instruments' { AcousticGuitar, ElectricGuitar, BassGuitar }

object AcousticGuitar() { translate X -18  scale 0.0254 }
object ElectricGuitar() { scale 0.0254 }
object BassGuitar() { translate X 18  scale 0.0254 }
```

| | |
| --- | --- |
| `AcousticGuitar` | A steel-string acoustic with a cutaway: a Grand Performance body, a 14-fret neck on a 25.4 in scale, a pin bridge, a tortoiseshell guard and a label inside.  `maker` is what the label says, `'Hand Made'` unless you say. |
| `ElectricGuitar` | A solid body with two cutaways: a bolt-on maple neck on a 25.5 in scale, three single-coil pickups under a white guard, and a vibrato bridge.  `finish` is the body's material, `GuitarTeal` unless you say. |
| `BassGuitar` | Its partner, on a 34 in scale: one pickup, a bridge of four barrel saddles and four wound strings.  `finish`, `GuitarGlossBlack` unless you say. |
| `GuitarTeal`, `GuitarGlossBlack` | The two finishes, each paint under a clear gloss coat.  Any material may be given as a `finish` instead: `object ElectricGuitar(GuitarGlossBlack)`. |
| `GuitarStand(yoke)` | A stand: a padded cradle the body rests in and a yoke `yoke` up -- 27 unless you say -- holding the neck.  A guitar in it leans back `GuitarStandLean` degrees and stands `GuitarStandRise` up, as below. |

**They are written in inches, and a scene unit is an inch**, the way the [furniture](#furniture) and the
[droids](#star-wars) are, so the numbers in the library can be checked against the published figures
directly; a scene in meters scales them by `0.0254`, as the example does.  **A guitar stands on its end pin
or strap button, on `y = 0`, neck up, with its top facing `-Z`** and its bass side toward `-X` -- the way
one stands on a stand, facing the room.  The acoustic stands 40.6 tall, the electric 38.3 and the bass 45.

A guitar in its stand, the two turned and placed as one:

```
import 'instruments' { ElectricGuitar, GuitarStand, GuitarStandLean, GuitarStandRise }

group {
    object GuitarStand()
    object ElectricGuitar() { rotate X GuitarStandLean  translate Y GuitarStandRise }
    rotate Y -10
    scale 0.0254
}
```

##### What they are built from

The acoustic's outline is traced from a photograph of its front taken square on, scaled by its lower
bout, and its heel's fittings placed from one of its back; the dealers' figures for the same model give
the rest, and they agree with the photograph to within a few hundredths of an inch -- the 14th fret of a
25.4 in scale lands on the body's end, where a 14-fret neck joins it.  The electric and the bass are
drawn to the published dimensions of the generic double cutaway, with no one maker's outline.  Neither
photograph is reproduced here.

Everything a close look finds is modeled: every fret, curved to its board's radius; the inlaid dots and the
rosette; the bridge, its saddle slanted for intonation and its pins; the strings running on from the
saddle round the tuners' posts; the tuners' bushings, gears and buttons; the electric's three-ply guard,
its black middle ply showing as a line at the edge; the pickups' pole pieces, the knobs, the switch, the jack
on the rim, the strap buttons -- the acoustic's on its heel, beside the heel's cap -- and the neck plate's
screws.  The bodies' edges are [rounded extrusions](advanced-surfaces.md#extrusion).

**The strings are wires**: [strands](advanced-surfaces.md#strand) whose material is metal, so each is as
fine as its gauge and still holds together across a picture.  An acoustic's four lower strings are
phosphor bronze wound over steel and its two highest plain steel; the electric's lower three are wound
nickel; all four of the bass's are wound.  A wound string is [brushed](materials.md#brushed-metal) round
itself, which is what its winding does to the light.

**The rounded bodies are what they cost**: under two point lights and with antialiasing, an acoustic
filling a 600 x 800 picture takes about fifteen seconds, and the three side by side in a 900 x 700 one
about a minute and a half.
`gallery/Local/interiors/three-guitars.igl` leans all three against a wall in the light from a window.

##### The drums

```
import 'instruments' { DrumKit, DrumSparkle }

Gold = material DrumSparkle([0.7, 0.52, 0.18])

object DrumKit() { scale 0.0254 }
object DrumKit(Gold) { translate X 80  scale 0.0254 }
```

Each drum, cymbal and stand is a piece of its own, made to whatever sizes it is asked for, and `DrumKit`
sets out a five-piece kit from them.

| | |
| --- | --- |
| `DrumKit` | A five-piece kit: a 22 x 18 bass drum with a 10 x 8 and a 12 x 9 tom on it, a 14 x 5.5 snare, a 16 x 16 floor tom, 14 in hi-hats, an 18 in crash and a 20 in ride, the pedal and the throne.  `finish` is the shells' wrap, `DrumRedSparkle` unless you say. |
| `Drum(diameter, depth, lugs, finish)` | A tom: its shell, a coated head over a clear one, a triple-flanged hoop on each and its lugs. |
| `SnareDrum(diameter, depth, finish)` | Ten lugs, a strainer and its butt plate, and twenty wires across the bottom head. |
| `FloorTom(diameter, depth, top, finish)` | Eight lugs and three legs, its batter head `top` above the floor. |
| `BassDrum(diameter, depth, finish)` | On its side on the floor, its front head toward `-Z` with a port in it, wooden hoops with claws and T-rods, and two spurs. |
| `Cymbal(diameter)` | Turned bronze, its edge on `y = 0` and its bell up, its grooves running round it. |
| `CymbalOnStand(diameter, height, tilt)` | A cymbal on a stand, its seat `height` up, tilted `tilt` toward the drummer. |
| `HiHat(diameter, height)` | The pair on their stand and pedal, the lower one on the stand's cup at `height`. |
| `SnareStand(height, diameter)`, `DrumThrone(height)`, `DrumPedal(center)` | The rest of the hardware. |
| `DrumSparkle(hue)`, `DrumRedSparkle` | The sparkle wrap, in any color, and in red. |

A drum's axis is upright with its batter head on top and its middle at the origin, so it can be stood
or hung anywhere; everything else stands on `y = 0`.  **The kit faces the audience at `-Z`**, its
drummer behind it at `+Z` on the throne; his left is `+X`, so the hi-hat is on the right as you face
the kit.  It is about 62 across, 48 from front to back and 53 tall to the top of its crash.

**The sparkle is glitter under a clear coat**: metal flakes, each tilted its own way by a fine
[normal](materials.md#roughening-the-surface), so each catches a lamp from an angle of its own.  It is
what makes a shell glitter, and it is also what makes one costly: detail that fine has antialiasing
look again at nearly every pixel of a shell, so a close look at three toms took about eight minutes at
900 x 400.

##### The grand piano

```
import 'instruments' { GrandPiano, PianoBench }

group {
    object GrandPiano()
    object PianoBench() { translate Z -17 }
    scale 0.0254
}
object GrandPiano(0) { translate X 70  scale 0.0254 }
```

| | |
| --- | --- |
| `GrandPiano(lid)` | A six-foot grand, 58.7 across and 73.2 long, its lid raised `lid` degrees on its prop -- 38 unless you say, the long prop -- or at 0 closed, its front flap lying flat. |
| `PianoBench(height)` | The pianist's bench: an adjustable artist's bench, a padded leather cushion 22.5 across and 14 deep on an ebony frame, its seat `height` up -- 19.5 unless you say.  It stands in the piano's own frame, so `translate Z -17` puts it where a pianist sits, and whatever then moves the piano moves it too. |

**It stands with its keyboard's front edge along `z = 0` and the pianist in front of it at `-Z`**, so its
spine, the bass side, is on his left at `-X`, its tail toward `+Z`, and its lid, hinged along the spine,
opens on the bentside.  Its outline is drawn to a Yamaha C3X's published size, 149 x 186 cm; the keys to a
6.48 in octave, 48.1 across, with the black keys in their twos and threes a little off the lines between
the white ones.

**With its lid up it is meant to be looked into.**  Under the lid are the soundboard and the gold iron plate
over it, open in five places, and over that all 234 strings: one copper-wound string to each of the lowest
ten notes and two to each of the next ten, all twenty overstrung across the tenor, and three plain steel
strings to every note above.  Each runs from its tuning pin at the front to a hitch pin two inches or so
inside the rim, wherever that falls, so the strings shorten toward the treble as the bentside sweeps in.  The
hammers stand under them in a slot across the plate's front, and a damper rests on every note below the top
twenty-one.

##### The keyboard

```
import 'instruments' { StageKeyboard, KeyboardStand, KeyboardBench }

group {
    object KeyboardStand() { translate Z 6.5 }
    object StageKeyboard() { translate Y 26 }
    object KeyboardBench() { translate Z -16 }
    scale 0.0254
}
object StageKeyboard(88) { translate [60, 26, 0]  scale 0.0254 }
```

| | |
| --- | --- |
| `StageKeyboard(keys)` | A stage keyboard of 61 keys unless you say -- or 73, 76 or 88, each beginning on its proper note -- in a black body with brushed aluminum end cheeks, its pitch and modulation wheels left of the keys, and on the slope behind them two rows of knobs, a lit display, buttons and a row of lit ones. |
| `KeyboardStand(height)` | Its stand: a single X of black steel, a foot along the floor under each leg and an arm at each top, padded where the keyboard lies, `height` up -- 26 unless you say. |
| `KeyboardBench(height)` | A padded vinyl bench on X legs, its seat `height` up -- 20 unless you say. |

**The keyboard stands in a piano's own frame**: its keys' front edge along `z = 0`, its player in front of
it at `-Z`, its bottom on `y = 0`.  On its stand it goes up the stand's height, and the stand goes under
its middle, 6.5 back; the bench goes 16 in front of the keys, as the example does.  A 61-key keyboard is 41.7
across and an 88-key one 56.5.

##### The speakers

```
import 'instruments' { SpeakerStack }

object SpeakerStack() { rotate Y -4  scale 0.0254  translate X -2.3 }
object SpeakerStack() { rotate Y 4  scale 0.0254  translate X 2.3 }
```

| | |
| --- | --- |
| `SpeakerStack` | A stage's speaker stack: a subwoofer with an 18 in driver, and on it a full-range cabinet with a 15 in woofer under a horn, both in black textured vinyl with steel corners. |

It stands on `y = 0` with its front toward `-Z`, 24 across -- its steel corners standing 0.4 proud either
side -- 26 deep and 64 tall.  The drivers are there to
be seen rather than behind a grille: each a steel frame, a rubber surround, a cone sunk back into the
cabinet and a dust cap, and the horn's mouth flaring back to its throat.  Two of them, toed in a little
toward the middle of the house, frame a stage in `gallery/Local/showcase/before-the-show.igl`.

#### Eagle

```
import 'eagle' { Eagle }

object Eagle() { rotate Y 30 }
```

| | |
| --- | --- |
| `Eagle` | The transporter of Moonbase Alpha, from *Space: 1999*: the command module, the spine, the fore and aft sections with their leg pods and landing legs, the four main engines, and the pod slung under the spine. |
| `EagleLaunchPad` | A launch pad of Moonbase Alpha: its flight deck, the elevator's cross in it ringed by landing lights, the flight control complex with the travel tube's terminal on it, the boarding tube, the travel tube on its pylons, and the service platform with its antenna. |
| `EagleLegTravel`, `EagleLength`, `EagleFullLength` | The numbers a landing is keyed by: how far the legs run out, at the drawings' size, the drawings' length and the length it is grown to. |

`Eagle(length, pod, extension, stowed)` takes a length, a name and two numbers, every one of them optional.

**The first is its length**, in **meters**: 30.48, a hundred feet, unless you say.  It **faces `+X`**,
port toward `+Z`, and the middle of its length is over `x = 0`, as the [spacecraft](#spacecraft) do -- but
it **stands on `y = 0`**, on the soles of its landing pads, since an Eagle is a thing that lands as well as
one that flies.

**The second is the pod slung under its spine**, by name:

- `'transporter'`, unless you say: the passenger module, a sliding door in either side and a door in either end;
- `'rescue'`: the same module, banded red;
- `'vip'`: the same module, painted orange, its sliding doors white but for the hourglass panel on each;
- `'laboratory'`: the science pod, its airlocks standing out to either side;
- `'freighter'`: a cargo pallet, black hazard stripes across its end blocks;
- `'none'`: nothing, the bare spine -- as any name it does not know is.

**The third is how far its legs are run out**, from 0, standing with its weight on their shock struts,
to 1, hanging free in flight with its pads 0.197 lower: `EagleLegTravel`, 0.15 at the drawings' size, and
grown with it.  The knee link behind each strut folds and opens to follow, solved as
[joints](animation.md#joints).  **The fourth is how far they are stowed**, from 0, out, to 1, drawn up
into their pods, each pad filling the cutout in its pod's underside, the faces cut back on its four wings
lying in the pod's lower slopes.

```
import 'eagle' { Eagle }

object Eagle(30.48, 'laboratory', 1, 1) { translate Y 12 }
```

##### A hundred feet, because the drawings' size is too small for a person

No size was ever given on screen.  The particulars on Geoffrey Mandel's general layout give one, 76 ft
(23.16 m), and at that size the passenger module's ceiling, by his own figure, is 1.54 m.  The cutaway of
its internal arrangement stands a crewman beside the craft about a thirtieth of its length tall, which makes
a six-foot man of an Eagle about 30.4 m long.  So the library draws it at the particulars' size, which every
measurement on the drawings can be checked against, and grows it to a hundred feet unless a scene says
otherwise: the ceiling then comes to 2.03 m and the sliding doors to 2.6.  `object Eagle(23.16)` is the
particulars' craft.

##### Built from the drawings, and from the studio models where they say nothing

The skeleton is Mandel's general layout of 1977 (Technical Schema TS-1075A): an outboard profile, the bow
and the stern, and a top plan, with scales and the particulars -- 23.16 m long, 9.2 m across the leg
pods, 4.26 m high, the passenger module 8.15 m long and 4.55 m wide.  Its three sheets agree with one
another to a sixth of a percent, and where they disagree in a detail the view that sees it end on wins.
The command module's panels and grooves, the leg pods' shape and the sections' bracing are from Briedis's
and Munro's drawings of the studio model, the inside of the engines' bells from the SpaceCraft sheet's
stern view, and the pods other than the passenger module from photographs of the studio models.  None of
them is reproduced here.

Everything is modeled rather than painted on:

- the command module's four windows are recesses, flat across and upright, cut into an egg whose panels
  are separated by grooves with rounded lips;
- the leg pods are octagonal all the way round, a square top and bottom sloping to a band whose outer
  face carries the thrusters;
- the sections' cross bracing leans in along the top and along the bottom, so that each is an octagon seen
  end on;
- the legs are struts, pistons and links, and stow;
- the engines' bells are shells with grooves round them and five nozzles inside each, behind which their
  tanks and the frame of paired struts between them stand;
- the passenger module's ribbed panels and door are recesses, its window panel stands proud with a
  bullnose along its eave, and each end of it, and of each section facing it, has a door: a trapezoid of
  eight triangular recesses.

The markings are [decals](materials.md#decals): the Moonbase Alpha emblem on the command module, the
passenger module and the laboratory pod, the leg pods' black crosses, the spine's red bands, the tanks'
orange bars, the checks round the spheres between the tanks, the rescue Eagle's bands, the VIP Eagle's
orange and the freighter's stripes.  The emblem is traced from a drawing of it, its white a plaque and its black the deep blue the
models carry.

All of this is what it costs: about three seconds to build each Eagle before the first ray, two of them the
command module's ninety-seven swept grooves, and the same again for every Eagle called with different
numbers.  Eagles called with the same numbers are built once and [shared](scene-files.md#one-shape-many-places).

##### Landing one on its pad

```
import 'eagle' { Eagle, EagleLaunchPad, EagleLegTravel, EagleLength, EagleFullLength }

Height = keys { 0: 12  4: 0 ease in out }
Legs = keys { 0: 1  4: 1  4.5: 0 ease out }
Tube = keys { 0: 0  5: 0  7: 1 ease in out }
Hang = EagleLegTravel * EagleFullLength / EagleLength

object EagleLaunchPad(Tube(time))
object Eagle(EagleFullLength, 'transporter', Legs(time)) {
    rotate Y 180
    translate [-0.1875, 4.6 + Height(time) + Hang * Legs(time), 0]
}
```

It comes down with its legs hanging free, touches at four seconds, and in the next half a second its
legs take its weight: as `extension` runs from 1 to 0 the struts run in, and the craft is lowered by
exactly what they ran in, `EagleLegTravel` grown to its length, so that its pads stay where they touched.
Then the boarding tube runs out to its side.

**The pad is written in meters too, east along `+X` and north along `+Z`**, about its own middle, on the
ground at `y = 0`; its deck stands 4.6 up.  It comes from a schematic of one at 1:762 with scales in feet
and meters.  An Eagle lands on the cross's east-to-west bar with a side to the boarding tube, which is to
the north.  **Its door is not at its middle**: its pod hangs 0.1875 aft of it, at its usual length, so nose
west, starboard to the tube, it stands at `x = -0.1875`, as above, and nose east, port to the tube, at
`0.1875`.  `EagleLaunchPad`'s number is how far the tube's cab is run out, from 0, drawn back into its
housing, to 1, its face against the bullnose along the eave of such an Eagle's pod -- the furthest out its
side reaches within the cab's height -- and its door square with the Eagle's.  Both are worked out for an
Eagle of the usual length: one longer or shorter has its door elsewhere and its side nearer or further, and
the cab runs into it or stops short of it.

The landing lights glow by [`emission`](materials.md#emission), so they read the same in sunlight and in
shadow.

`gallery/Local/animation/an-eagle-lands.igl` is a landing on the floor of the crater Plato, where the
series put the base, lit as the Moon is: one hard sun low over the rim, a black sky with the Earth in it,
and nothing but a faint earthshine in the shadows.  Its ground is NASA's elevation model of the Moon, made
into two height maps that are not part of the repository; the scene says where the data is to be had and
how the maps are made from it.

#### Ringworld

Larry Niven's Ring round its star: a band a million miles wide and ninety-five million in radius, walled along
both edges, spinning for its gravity, with a ring of shadow squares close about the star to make its nights.

```
import 'ringworld' { Ringworld }

object Ringworld()              // here at noon, halfway across
object Ringworld(0, 0.5)        // here at midnight, under a shadow square
```

| | |
| --- | --- |
| `Ringworld` | The whole of it: the floor, its air, the rim walls, the shadow squares and the star. |
| `RingFloor`, `RingAir`, `RingWalls`, `ShadowSquares`, `RingSun` | Its pieces, for a scene that wants less. |
| `RingArchLights` | The light the Arch gives at night, as a row of lamps along it. |
| `SpillMountains`, `SpillMountain` | A row of the mountains along the foot of a rim wall, and one of them. |
| `FistOfGod` | The mountain a thousand miles high, punched up from beneath, named `'fist'`. |
| `RingRadius`, `RingWidth`, `RingWallHeight`, ... | Its figures, in meters. |

**The origin is a place on the Ring's floor, and the star is straight up from it**, at `[0, RingRadius, 0]`.
A scene is set somewhere on the floor and the camera wants to be near it, so that is where the numbers are
small: land, trees and lakes are built about the origin as on any other ground, standing on `y = 0` -- the
Ring's own floor runs `RingFloorDrop`, 250 meters, under it, so a scene's land covers it.  The Ring runs on
spinward along `+Z` and back along `-Z`, curving up toward the star, and its width runs along `X`.

`Ringworld(across, day, around)`: **`across`** is how far the origin stands from the middle of the Ring's
width toward `+X`, nought for the middle, `RingWidth / 2 - 500000` for 500 km from the wall; **`day`** is the
share of a day past noon there, nought noon and a half midnight, which is where the shadow squares stand;
**`around`** is how far spinward the origin is of the oval Great Ocean, in degrees.

##### What it looks like from the ground

**The Arch is the rest of the Ring.**  From the floor it rises out of the haze spinward and antispinward and
meets itself overhead, a band narrowing as it climbs: a strip of it `e` degrees up is `2e` degrees round the
Ring and as wide as the Ring over its distance, `2R sin e`, so four degrees across five up and a third of a
degree at the zenith.  **It lies in a plane through the eye, so an ordinary camera always sees it as a
straight spire** rising from the horizon; a [`fisheye` or `ultraWide`](cameras.md#projections) one looking
across the Ring and up bends it into the arch it is.  It is broken by night where the shadow squares shade
it, and the shadow squares themselves stand along it near the star.

**The floor glows rather than being lit.**  The star is always overhead, so the light falling on the land is
the same everywhere it is not in shadow, and the floor is given it as its own `emission` with the night laid
over it; it lights nothing and casts nothing, and a scene's own land is lit by its own lights -- a distant
light straight down for the star, and a sky light for the blue overhead.  Its land, seas and clouds are laid
at the sizes that read from across the Ring, so a scene builds the land it stands on itself.

**The air is the sky.**  It is a shell over the floor thinning upward as the Earth's does, eight kilometers
of it at the floor's density, taking out three fifths of what a clear day's air takes and glowing its own
blue by day, nearly white along the horizon; at night it glows a five-hundredth as much.  Seen through twice -- ours and the far side's own -- the Arch is
pale.  The air's density is worked out place by place, so it is walked rather than answered exactly; it is
one shell rather than layers because a ray is followed through only four faces that let light through
unless [`trace depth`](context.md#trace-depth) says more, and a look at the Arch through layered air crossed seven.

**At night the Arch is the light**: a thousandth of the day's, more or less, and coming evenly from every
height along it, since a strip of it `e` up is as wide as the sine of `e` falls and lights a level place by
that same sine.  `RingArchLights(day, count, shine)` lays that out as `count` lamps along the Arch, each as
bright as the strip it stands for, lit or dark as the floor there is at `day`, and dimmed by the air between.
`gallery/Local/showcase/ringworld-at-midnight.igl` raises the camera's exposure four and a half stops for it.

##### The rim walls, the spill mountains, and Fist-of-God

**The rim walls are scrith, milky gray, and dark.**  They stand upright under a star overhead, so they are lit
only at a graze and by the sky, and from inside the air one is hardly brighter than the sky in front of it.
From over the air it is a gray plane where the stars stop.  **The spill mountains** are where the Ring's soil
comes back, washed down to the seas, pumped up through the walls and let fall at their feet: half-cones some
fifty kilometers high, `SpillMountains(across, side, first, count, spacing, height)` laying `count` of them
along the foot of the wall on the `+X` side (`side` 1) or the `-X` side (-1), the first `first` meters
spinward of the origin and the rest every `spacing` meters, 1,500 km unless said -- the books say only that
they are evenly spaced.  **Fist-of-God**, `FistOfGod(height, wide)`, is a spike with hollow flanks and a
crater for a summit, a thousand miles high and two thousand across its foot, standing on the origin; place it
far off, on `y = -RingFloorDrop`.  Most of it stands above the air.

##### Where the figures come from

The Ring is described in Niven's *Ringworld* (1970) and its sequels; where those are silent, the figures are
those of the Ringworld role-playing game Chaosium published under license in 1984.  **The Ring**: 95 million
miles in radius, 997,000 miles wide, walls 1,000 miles high, spinning at 770 miles a second for 0.99 g.
**The star**: a yellow dwarf a little smaller and cooler than the Sun.  **The shadow squares**: twenty, each
1.6 by 4.18 million kilometers and 9.66 million from the next, in a ring of their own about the star, joined
by wire; they shade any place on the Ring for nine of its thirty-hour days, which is the share of their ring
they fill.  **The Great Oceans**: two, half a turn apart, one an oval and the other a ragged four-pointed
star; their size is not given, and here they are about two and a half million kilometers long.  **Scrith**,
what the floor and walls are built of: milky gray and translucent, as the Ringworld wiki has it; the game
calls the walls black.

The gallery's four are `gallery/Local/showcase/ringworld-at-noon.igl`, `ringworld-at-midnight.igl`,
`ringworld-at-the-rim-wall.igl` and `ringworld-from-space.igl`.

### Where Libraries Live

Libraries live under your home directory, at `.rayTracer/Libraries`, beside the
[font catalog](fonts.md#the-font-catalog) — the two are the same sort of thing: material the
ray tracer keeps for itself rather than material a scene supplies.  The directory is shared
across every scene you render, so a library need only be added once.

A library is a plain `.igl` file of `Name = definition` assignments, so you can open one and
read it like any other scene file.  A scene may also keep a library of its own right beside
it: a name is looked for next to the scene first and among the shared libraries second, with
or without the `.igl` on the end.  Looking beside the scene first means a scene can carry a
small library of its own, or put one in front of a shared one under the same name.

A library may hold anything that leaves a name behind — a value, a material, a surface, and since
scenes gained a language of their own, a [function or a primitive](scene-files.md#things-of-your-own)
as well.  It keeps its own workings: what a library writes for itself stays in the library, and only
the names a scene asks for cross over.  See
[Importing from a library](scene-files.md#importing-from-a-library) for what that means and where the
line falls.

A hand-written library is nothing more than named definitions in a file:

```
// mine.igl — a small library of my own.
Copper = material {
    pigment color [0.72, 0.45, 0.2]
    specular 0.8  shininess 120  reflective 0.3
}
Jade = material {
    pigment color [0.2, 0.6, 0.45]
    specular 0.4  shininess 60
}
```

A scene sitting beside it imports from it exactly as it would from a shared one:

```
import 'mine' { Copper, Jade }
```

### Seeing What You Have

```bash
RayTracer libraries --list
```

```
/Users/you/.rayTracer/Libraries
  Library   Definitions  Source
  --------  -----------  ----------------------
   finish             8  POV-Ray's finish.inc
   glass            138  POV-Ray's glass.inc
   golds             82  POV-Ray's golds.inc
   metals           125  POV-Ray's metals.inc
   skies              7  POV-Ray's skies.inc
   stars              6  POV-Ray's stars.inc
  stones1            87  POV-Ray's stones1.inc
  stones2            16  POV-Ray's stones2.inc
  textures           97  POV-Ray's textures.inc
   woods             46  POV-Ray's woods.inc
```

The first column is the name a scene imports by, the second is how much the library holds, and
the third is where a converted library came from — a library of your own has nothing there to
say.

### Adding a Library of Your Own

A library of your own — a file like `mine.igl` above — can be installed for every scene to
share, rather than kept beside one scene, by importing it:

```bash
RayTracer libraries --import mine.igl
```

This copies the file into the library directory under its own name, so `mine.igl` becomes the
library `mine`.  Before it copies anything it reads the file through, so a file that will not
parse is turned away here rather than the first time a scene reaches for it.

A library may hold **only definitions** — `Name = …` assignments, functions and primitives — and the
imports they lean on, as `buildings` takes its windows from `windows`.  A file that also carries a
surface, a camera, a light or a `render` command is refused, since an import is meant to bring
across named definitions and nothing else; anything else would be dragged into every scene that
imported it.  Use `--dry-run` to check a file and see what it would bring without writing
anything, and `--overwrite` to replace a library of the same name that is already there.

### Bringing POV-Ray's Textures Across

POV-Ray ships a large collection of finishes, metals, glasses, stones and woods in its
`include` directory, and `--import` can convert them all at once when you add `--povray`:

```bash
RayTracer libraries --import /path/to/povray/include --povray
```

`--povray` says the thing being imported is a whole POV-Ray distribution to convert rather than
one `.igl` file to copy, so `--import` is pointed at the `include` directory of a distribution —
the one holding `glass.inc`, `metals.inc` and the rest.  From a stock distribution it writes ten
libraries holding a little over six hundred definitions, and reports what each became:

```
  Library    Materials  Pigments  Interiors  Values
  ---------  ---------  --------  ---------  ------
  woods             34        12          0       0
  golds             55         0          0      27
  metals           105         0          0      20
  glass             17         0         13     108
  stones1           83         0          0       4
  ...
```

The exact counts depend on which distribution you point it at.  A **material** is a full
surface finish; a **pigment** is a color or pattern on its own; an **interior** carries the
index of refraction that makes glass bend light; and the **values** are the named colors and
numbers the rest lean on.

#### Names

POV-Ray marks what a thing is with a prefix, and the converter says it in a word at the end
instead: `T_Gold_3C` comes across as `Gold3CMaterial`, `P_Silver1` as `Silver1Color`,
`I_Glass3` as `Glass3Interior`.  Each definition carries POV-Ray's own name in a comment right
above it, so you can find a thing by either name:

```
// T_Gold_1A
Gold1AMaterial = material {
    // ...
}
```

#### What does not come across

Not everything can be converted — POV-Ray's include files contain macros and constructs with
no simple equivalent here — and the verb says what it had to leave behind, grouped by reason so
that one cause standing for dozens of definitions reads as one line rather than a long list.
Each is reported with its count and an example; the reasons themselves are in plain words, like
these:

```
  This is not something a library can hold.
  A gradient runs between axes, which we cannot express.
  Only the bottom layer's finish came across; the ray tracer has one finish for a surface.
```

`--details` lists every affected definition instead of the counts.  Two of POV-Ray's files,
`colors.inc` and `consts.inc`, are read only for the names they define and are never written
out as libraries of their own.  `ior.inc` is left out on purpose: its indices of refraction are
worth having, but they are already available as
[named indices](materials.md#transparency-and-interiors) — `ior Glass`, `ior Diamond` and the
rest — with no import at all, and a second copy under different names would be a trap rather
than a convenience.

#### Names in more than one library

A few names are declared by more than one library — POV-Ray defines some metal finishes in both
`golds` and `metals`, and defines glass in both `glass` and `textures` — and the verb points
these out at the end, naming each one and where it comes from.  A scene that imports from only
one of the two is unaffected; the warning is there for the scene that reaches into both, since
it gets whichever was read last.

#### Trying it first, and doing it again

`--dry-run` converts and reports without writing anything, so you can see what you would get
before any of it lands on disk:

```bash
RayTracer libraries --import /path/to/povray/include --povray --dry-run
```

Importing will not quietly replace libraries already there; pass `--overwrite` when replacing
them is what you mean:

```bash
RayTracer libraries --import /path/to/povray/include --povray --overwrite
```

One thing to know: a fresh import does not remove libraries it no longer produces.  If a later
version of the ray tracer stops generating one, the old file stays until you take it out
yourself.

### Using an Imported Definition

An imported material is a material like any other, so it can be worn as it is or
[adjusted](materials.md#naming-and-reusing) on the way — named, then followed by a block
saying what to change:

```
import 'golds' { Gold3CMaterial }
import 'glass' { Glass3Material, Glass3Interior }

sphere {
    material Gold3CMaterial { reflective 0.6 }
    translate [-1.5, 1, 0]
}
sphere {
    material Glass3Material { interior Glass3Interior { clarity 7 } }
    translate [1.5, 1, 0]
}
```

Because an import brings in only what you name, the two interiors and dozens of other glasses
that `glass` also holds stay out of the way.

### Removing a Library

```bash
RayTracer libraries --remove golds
```

The name may be given with or without the `.igl`.  This only removes the library file; a scene
that still imports from it will fail to find it the next time it is rendered.  With `--dry-run` it
checks that the library is there and removes nothing.

### FontAwesome Icons

The `libraries` verb also keeps the [FontAwesome](https://fontawesome.com) icons a scene can use
as [2D paths](advanced-surfaces.md#icons).  Download a FontAwesome zip and install it once:

```bash
RayTracer libraries --fa-zip fontawesome-free.zip
```

This copies the zip in beside the libraries, as the ray tracer's own, so every scene can read its
icons.  Install it exactly as downloaded — there is no need to unpack it, and the folder the
download wraps everything in does not matter.  The file must be a FontAwesome zip — one holding an
`svgs` folder of icon outlines — and installing a new one replaces the one before it.  A path then
names an icon as `style:name`, or just `name` for the `regular` style; see
[Icons](advanced-surfaces.md#icons).

### A note on the command names

Most of these have a short form as well — `-i` for `--import`, `-p` for `--povray`, and
`-l`, `-r`, `-o`, `-d`, `-n` for the rest; only `--install` and `--fa-zip` have none — so converting
a POV-Ray distribution is often written:

```bash
RayTracer libraries -i /path/to/povray/include -p
```
