## The Context Block

Most of what a scene says is about the world — where things are, what they are made of, how
they are lit.  The context block is about the *rendering* instead: how the picture is drawn
rather than what is in it.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="images/context/contextClause-dark.svg">
  <source media="(prefers-color-scheme: light)" srcset="images/context/contextClause.svg">
  <img alt="The context block" src="images/context/contextClause.svg">
</picture>

Everything in it has a sensible default, so the block is optional and many scenes leave it
out entirely.  Its value is that a scene can fix how it renders rather than depending on
being invoked the right way:

```
context {
    parallel pixel scanner
    angles are degrees
    no gamma
}
```

Several of the settings this block may contain can still be overridden from the command line,
but never the other way about — see [How a setting is decided](getting-started.md#how-a-setting-is-decided).

If a scene contains more than one context block, they are treated as if there was only one.
The values accumulate so if a setting is specified more than once, either in the same block
or across multiple blocks, the last one wins.

### Image Information

The `info` block records who made the picture and what its title is and other types of
metadata for the image.  What it holds is written into the image file's own metadata (if
the image file format supports it), so it travels with the picture rather than living only
in the scene file.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="images/context/infoClause-dark.svg">
  <source media="(prefers-color-scheme: light)" srcset="images/context/infoClause.svg">
  <img alt="The info block" src="images/context/infoClause.svg">
</picture>

```
context {
    info {
        title 'A Documented Scene'
        author 'A. Scene Author'
        description 'Showing what the context block can fix.'
        copyright 'Public domain'
    }
}
```

The fields are `title`, `author`, `description`, `copyright`, `software`, `disclaimer`,
`warning`, `source` and `comment`.  Each takes a string.  How they are stored depends on the
image format — PNG keeps them as text chunks, which is why the example above comes back out
of the file with its title and author intact.  The renderer defines a variable called,
`__software__` that provides a suitable value for the `software` metadata field.  You can see
examples of its use in the Challenge book gallery pictures.

The complete example is
[`docs/examples/context/settings.igl`](examples/context/settings.igl).

### Angles

The angles a scene writes in its clauses — a rotation, a spotlight's `radius` and `falloff`, a
camera's field of view, a joint's turn, a field's `turned`, a roof's slope — are read in whichever
unit this setting names:

```
angles are degrees
angles are radians
```

Degrees are the default, so `angles are degrees` says out loud what was already true.  Rather
more than half the gallery scenes write it anyway, and that is a reasonable habit: a scene
that turns things is easier to trust when it states which unit it means.  Write
`angles are radians` only if you would rather work in radians.  The setting holds from where it
is written onward, not over the whole file: an angle is read in whatever unit was last said above
it, so write it before anything that turns (see
[Angles are radians](scene-files.md#angles-are-radians)).

Three things keep a unit of their own whatever this says.  A physical sky's `sun elevation` and
`sun azimuth` are always in degrees, a ribbon's `twist` always in radians, and the trigonometric
functions in an expression always work in radians — see
[Angles are radians](scene-files.md#angles-are-radians).

### Gamma

Gamma correction bends the light on its way out of the renderer into the values a picture file
holds.  A file spends its values where an eye can tell them apart, steeply through the darks and
gently through the lights, and a viewer bends them back into light as it shows them.

| Written | What it does |
| --- | --- |
| `apply gamma` | Turn gamma correction on. |
| `no gamma` | Turn it off. |
| `gamma 2.2` | Write with a plain power of this gamma instead of the sRGB curve. |

Correction is on by default, and it writes with the **sRGB curve**: the one every viewer reads
a picture with, since a PNG that says nothing of how it was written is taken to be sRGB.  It
follows a 2.2 power closely everywhere but the deepest darks, where it runs straight down to
black.  Until October 2026 the renderer wrote a plain 2.2 power instead, and a viewer showed the
darks brighter than they were worked out to be -- a thousandth of white as three and a half
thousandths.  Giving a `gamma` writes the plain power it asks for, and a PNG then says so of
itself, so that a viewer that heeds it reads it back rightly.

A great many of the gallery scenes write `no gamma`, which is
worth understanding: with correction off, the numbers a scene writes for its colors are the
numbers that reach the file, so a material's color can be reasoned about directly.  With it
on, the picture generally looks better on an ordinary screen.  Neither is wrong; they answer
different questions.  A file that holds light -- OpenEXR, Radiance or a float map -- is never
curved either way: it is written as the light itself.

### Film Curve

A screen stops at white, and light does not.  What becomes of light brighter than white is the
film curve's to say.

```
context { film curve agx }
```

| Written | What it does |
| --- | --- |
| `film curve soft` | The default.  Leaves each channel below eight tenths of white alone, and eases each that is brighter toward white by itself. |
| `film curve neutral` | Leaves light below eight tenths of white alone, and eases what is brighter toward white keeping its hue, paling it as it goes. |
| `film curve agx` | A film's curve over the whole range: softer and less saturated, with room for light sixteen times brighter than middle gray.  A scene wants [exposing](cameras.md#exposure) for it. |
| `film curve none` | Cuts each channel off at white. |

**Cut off at white, a highlight loses its shading.**  Where the light runs past white the
picture goes flat, the shape of a lit cheek or a lamp's glass gone with it.  Film and a camera's
sensor take light beyond a point less and less instead, so it climbs toward white without
arriving and keeps its shading on the way.  Every render cut off at white until October 2026;
`film curve none` still does.

The soft curve changes nothing below eight tenths of white, so a scene's colors come out as
they were written; a white wall in full light shows at nine tenths of white, leaving room above
it for what is brighter.  It eases each channel by itself, as each of a color film's layers
takes its own color, so a bright orange runs through yellow on its way to white -- which is how
a flame comes out in a photograph.  What it cannot do is keep a very bright pure color: each
channel still runs up toward white, so a spectrum cast too brightly on a wall comes out in flat
blocks of violet, cyan, yellow and red, as it would on film.  The neutral curve keeps a color's
hue instead, paling it toward white, which suits a product shot where a bright red must stay
that red -- and turns a flame peach and a sunset beige.
AgX is the curve Blender uses: it reshapes the whole range, so a scene tuned for the soft curve
looks paler and flatter under it until it is exposed for it.

With `no gamma` there is no curve either: the numbers a scene works out reach the file as they
stand, cut off at white.  A file that holds light is written exposed but undeveloped, for
developing elsewhere.  `--film-curve` on the command line takes the place of the scene's.  An [image pigment](pigments-and-patterns.md#image-pigments) follows the scene: with correction
on, a picture's values are turned into the light they stand for, and with it off they are taken as
they stand, like every other color in the scene.

### Shadows

| Written | What it does |
| --- | --- |
| `no shadows` | Let nothing in the scene cast a shadow. |

Everything is then lit as though nothing stood between it and the lights.  It covers the whole
scene, wherever in the file the block is written, and `--no-shadows` on the command line does the
same for a scene that does not ask for it.  To spare a single surface its shadow instead, give it
[`no shadow`](surfaces.md#no-shadow).

### Ambient

`ambient` is the fraction of its own color a surface shows regardless of any light reaching
it.  It stands in for light bounced about the scene, which this renderer follows only when a scene
[asks it to](#bounced-light): without it, everything an actual light misses would be pure black,
and a shadow would read as a hole rather than as a shadow.  Each material either names its own or
takes what the scene settles on it — see [Materials](materials.md).

That is a reasonable default for a scene lit like daylight, and quite wrong for one lit by a
candle or a street lamp, where the fudge is the same size as the light.  A scene can turn the
whole lot up or down at once:

```
context { scale ambient by 0.25 }
```

Every material's ambient is multiplied by that number, whether the material named the value
itself or was given the default.  This is the only way to reach the ones that named their
own, which matters most when the materials come from a library: a scene using `buildings`,
`roads` and `vehicles` inherits some eighty explicit ambient values it did not write and
should not have to edit.

`scale ambient by 0` removes the stand-in altogether, leaving only light that was actually
traced.  Sensible for a night scene with its own lamps in it, and a good way to see how much
of a picture the fudge was really carrying — usually less than you would guess.
`gallery/Local/towns/a-street-after-dark.igl` does exactly that, and records the
measurement in a comment: its lamps turn out to be doing about 98% of the work.

There is a related default worth knowing.  A material that never mentions ambient is given
0.1, unless the scene contains a [sky light](lights.md), in which case it is given 0 — a sky light
delivers the surrounding light for real, so the stand-in for it would be counted twice.  Both are
settled before this scaling is applied.  A scene that asks for [bounced light](#bounced-light) goes
further and drops every material's ambient, named or not.

### Scanners

A scanner decides how the work of tracing pixels is handed out.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="images/context/scannerClause-dark.svg">
  <source media="(prefers-color-scheme: light)" srcset="images/context/scannerClause.svg">
  <img alt="Choosing a scanner" src="images/context/scannerClause.svg">
</picture>

| Written | What it does |
| --- | --- |
| `serial scanner` | One pixel after another, on a single thread. |
| `parallel line scanner` | Whole lines handed out across threads: rows when the picture is taller than wide, columns otherwise. |
| `parallel pixel scanner` | Individual pixels handed out across threads. |

The choice affects only how long the render takes; the picture is identical either way.
`parallel pixel scanner` is usually the fastest, and is what the gallery scenes use, because
it keeps every thread busy even when one part of the image is far more expensive than
another — which is exactly what happens when some of the scene is glass and the rest is a
plain floor.  `serial scanner` is mostly useful when you are chasing a bug and want the work
to happen in a predictable order.

### Anti-Aliasing

A scene may say how hard to work at the edges within a pixel:

```
context {
    antialiasing depth 1
    antialiasing threshold 0.5
}
```

| Written | What it does |
| --- | --- |
| `antialiasing depth` | How many times the sampler may look further into a pixel. |
| `antialiasing threshold` | How far two samples must disagree before it does. |

Either one on its own turns the adaptive sampler on, since neither number means anything
without it; `depth` alone leaves the threshold at its usual value, which is the common case.
Nothing said means no antialiasing at all, which is what makes it worth saying.

**A scene that needs antialiasing should say so here rather than rely on being rendered with
the right flag.**  `-a`/`--antialias` on the command line still overrules whatever the scene
asked for — see [Command Line Options](getting-started.md#how-big-and-how-good) — but a scene
that only ever said it on a command line has not really recorded it: the next person to render
it, or a sweep that re-renders the whole gallery, gets a picture with the edges left rough and
no indication that anything was lost.  That is not hypothetical; it is how three gallery images
came to be replaced with worse ones.

**Depth is for edges, not for grain.**  Where the light is grainy the sampler splits pixels for the grain as it
would for an edge, and smooths it little for what that costs.  A scene lit mostly by [bounced light](#bounced-light)
is better given `antialiasing depth 0`, which looks at every pixel in five places and no closer, or a high threshold,
and the time spent on more `diffuse samples`.  So is one that is [denoised](#denoising) and lit by a sky, an area
light or a glow, or blurred by its camera, whose light is grainy until it is: at a threshold of 0.1 and a depth of 2,
a slatted fence took nearly three times the rays for that grain under a sky, half as many again under an area light
and a third as many again before a glow, and pictures blurred by a lens or a shutter from a fifth to two thirds more.
At 0.4 and a depth of 1, none of them took more than 2% more.

### Rough Reflections

A [rough surface](materials.md#roughness) sees what it mirrors as a blur, and finds the blur by
looking in many directions and averaging:

```
context { reflection samples 32 }
```

The usual number is 16.  More makes a large glossy surface smoother and costs more on every pixel
of it; fewer is quicker and grainier, which is often fine for a draft or for surfaces that are
small in the picture.  Antialiasing adds to it, since every sample within a pixel looks in its own
set of directions.

Only the first rough surface a ray meets spreads it this way.  A ray already one of a spread, and
every bounce after it, looks in one direction only, so two rough surfaces facing each other cost
the samples once rather than raised to the power of the bounces.

### Subsurface Samples

A surface whose light [comes up from under it](materials.md#light-under-the-surface) -- wax,
marble, skin -- follows many walks under itself at each place and averages them:

```
context { subsurface samples 128 }
```

The usual number is 64.  A surface the eye sees directly, or in a smooth mirror or through clear
glass, takes them all; one met along a spread of rays -- a rough surface's blurred reflection,
frosted glass, glass splitting its colors, or bounced light -- takes one walk, since there many paths
are averaged anyway.

### Weathering Samples

The patterns that say where weather gathers -- [`crevices` and `edges`](pigments-and-patterns.md#where-weather-gathers)
-- look about each place they are asked about in a number of directions:

```
context { weathering samples 128 }
```

The usual number is 64, which comes within a few percent of the answer looking in every direction would
give; fewer shows as grain at the edges of grime, which dirt has anyway, and more is smoother.  That many
is for what the eye sees first.  What it sees in a rough surface's blurred reflection, or what bounced
light finds, looks about in an eighth as many, since there many paths are averaged anyway; without that, a
weathered model beside rough metal took twenty-seven times as long to render.  Even so, weather costs: each
place looked about is a hundred or so short rays, and a picture of two droids, one of them weathered, took
eight to twelve times as long as the same picture with both clean.

### Media

How hard to work at a [medium](scene-files.md#filling-that-space) -- a haze, smoke, a cloud, the glow
of a flame -- is said here, rather than with what the medium is made of:

```
context {
    medium samples 48
    medium bounces 3
}
```

| Setting | Default | What it does |
| --- | --- | --- |
| `medium samples` | 16 | How many places along a ray's crossing of a medium are asked what light reaches them, where the medium [scatters](scene-files.md#scattering), and how many steps it is walked in, where its density or its glow varies. |
| `medium bounces` | 0 | How many further turns of the light's path through a scattering medium are [followed](scene-files.md#multiple-scattering) past the first. |

Each is the default for every medium in the scene; a medium that needs more care than the rest may
name its own `samples` or `bounces`.  Too few places show as speckle in a crisp shaft of light, the
same in every render; the cure is more places.

**Light turned more than once loses some of a medium's tint.**  A path followed past its first turn goes
as far between turns as the average of the medium's colors would carry it, every color alike, so where
a medium stops one color sooner than another -- a blue haze, a reddened smoke -- the stretches between
the turns tint nothing, and what it has turned twice or more comes out grayer than it should.  The
light of the first turn, straight from the lamps, keeps the tint, and so does what each turn keeps of
each color.

### Trace Depth

A ray from the eye that meets a mirror or glass goes on -- mirrored, and through -- and is followed four
surfaces deep, after which it brings back nothing.  Four is plenty for most scenes and too few for some:
looked through, a tumbler of water is eight surfaces deep, glass and water and glass again on each side,
and followed through four the water comes out black.

```
context { trace depth 12 }
```

Glass sends every ray both ways, mirrored and let through, so followed deeper the ways a ray goes double
at every surface; nearly all of them are worth next to nothing, a twenty-fifth of a twenty-fifth of what is
left.  So a scene that says how deep to trace also leaves alone any way worth less than a 1024th of its
pixel.  A tumbler of water and a wine glass took ten minutes followed twelve deep every way, and a minute
this way -- against 44 seconds followed four deep, with the water black -- differing in one pixel in
twenty-eight by at most four levels in 255.

| Setting | Default | What it does |
| --- | --- | --- |
| `trace depth` | 4 | How many surfaces a ray from the eye is mirrored or bent at before it is followed no further. |

### Bounced Light

Light does not stop at the first thing it lands on.  A sunlit wall lights the floor in front of it, a
red rug puts a warm cast on the white wall above it, and the sand under a figure lights the shaded side
of everything standing on it.  `ambient` is a flat stand-in for all of that; this follows it instead:

```
context { diffuse bounces 2 }
```

Each matte surface then looks out in a spread of directions -- more of them where it faces, in
proportion to how squarely, exactly as a matte surface weighs the light it takes -- and takes its share
of everything it finds there: other surfaces lit by the lamps, what they mirror, what shines through
them, and their own bounced light in turn, as many times over as `diffuse bounces` says.  Asking for it
takes `ambient` away altogether, even where a material names its own, as a curated library's materials
do: what the fudge stood in for is now being followed.  What glows of its own says
[`emission`](materials.md#emission) instead, and is seen by its neighbors as the light it is, which is
how a lit window or a glowing lampshade lights the room around it.

**What glows is looked at directly, as a lamp is.**  A small bright thing -- a lampshade across the room,
a lit panel -- is found by one direction in hundreds, and every time it is, it lights the place looking as
brightly as all the other directions together: the nook under a desk lit by a lampshade came out
blotched however many directions were taken.  So in a scene that follows bounced light, every surface
that glows is also one light: each of its samples picks one of the glowing surfaces, in proportion to how
bright it is and how much of the view it may fill -- the ball round it, or a row of small ones along
anything long and thin, as a neon tube is -- picks a direction toward it, and sends a shadow ray.  The
place takes on average exactly what its directions found by chance, only steadily, and right beside a
glowing panel or a sign as steadily as across the room.  A glowing surface also puts its highlight
on a shiny one, as a lamp does, and is shared with a rough surface's reflection rather than found by it
alone, so a lampshade in a varnished desk is a soft patch rather than glitter.  However many things glow,
it costs `emission samples` shadow rays a place; a scene without bounced light has no such light, and
its glows light nothing, as ever.  A thread of neon a meter long fills so thin a slice of the view that a
place beside it wants more than the default -- `gallery/Local/lights/a-bar-after-hours.igl`, a bar lit by
nothing but its signs and a strip of LEDs, looks at them from 64.

| Setting | Default | What it does |
| --- | --- | --- |
| `diffuse bounces` | 0 | How many times light is followed from one matte surface to the next. |
| `diffuse samples` | 32 | How many directions the first matte surface along a path looks in -- or, with a [cache](#a-cache-of-bounced-light), each of its records, the pixels looking round themselves in a sixteenth as many. |
| `emission samples` | 16 | How many places the glowing surfaces are looked at from, as a light, at every surface a ray from the eye meets, directly or in a mirror or a rough reflection; a surface met along a bounce looks at one. |

**Each bounce is fainter than the last** by the surfaces' own color: a room of white walls taking 0.8
of the light gives back 0.8 of it, then 0.64, then about half, so two or three bounces is most of it in
a bright room and one is most of it outdoors.  **Only the first surface spreads**, as with
[rough reflections](#rough-reflections): every surface after it looks in one direction and asks each
lamp about one of its samples, so a second bounce costs about what the first did rather than its square.
What a modest count costs is grain, which the samples within a pixel average away; more `diffuse
samples` settles it further.

**Nothing is counted twice.**  A direction that runs straight out to the sky finds what a sky light
has already counted, and a sky with no sky light is a backdrop rather than a light, so it brings back
nothing; one that runs straight through a glowing volume that [gives light](surfaces.md#a-surface-that-gives-light)
brings back only what the volume lets through; one that runs straight into a glowing surface finds it
black, its light having been counted by the light of the glowing surfaces.  Lamps, panels and suns
cannot be met by a ray at all.
A straight run goes on through smooth glass as though the glass did not bend it, unless the scene asks
for [caustics](#caustics): a lamp's shadow ray passes such glass straight, so the sky seen through a
window has been counted already, and found again through the pane it would be counted twice.
Anything found another way -- the sky in a mirror, a lamp's pool of light on a wall, a glow that gives
no light of its own -- is light no lamp could have found, and counts.  And bounced light passes what a shadow ray passes:
anything set out with `no shadow` and the bulb round a lamp, which stand for a light rather than being lit
by one.  So a lamp's glowing bulb, or a painted sun's disc, is not counted again as a glowing thing --
and does not turn up, as it would, as bright specks wherever one bounce in thousands happened to find it.

**Hair takes bounced light too.**  A strand of [hair](advanced-surfaces.md#how-hair-is-lit) looks round
itself over the whole sphere -- it takes light from behind as much as from in front -- and takes what it
finds by how it scatters light, a strand finer than a pixel looking in only its share of the directions,
so that a pixel's pile looks round about as often as one surface would.  What the light among its own
strands carries is not counted again: a direction that meets another strand of the same hair, or what it
grows from, takes from there only the light that came from beyond the hair.  So fur by a fire is lit by
the walls the fire lights, as everything else is.  A strand whose own material is a metal is a
[wire](advanced-surfaces.md#strand), shaded as a surface, and takes bounced light as any surface does.  The light among a head of hair is gathered before the first pixel; hair on a shape that
is shared among many places is gathered for each place it stands, as the first ray meets it there, at
up to about 25 MB a place.

#### A Cache of Bounced Light

Bounced light changes slowly across a surface, even where the light falling straight on it does not:
the pool under a lamp has a hard edge, but the light that pool throws onto the wall beside it is a soft
wash.  So it need not be worked out afresh at every pixel:

```
context {
    diffuse bounces 3
    diffuse samples 2048
    diffuse cache
}
```

With `diffuse cache`, the first surface a ray from the eye meets no longer looks far for its bounced
light itself.  Before the first pixel, the renderer works out the light arriving from far away at
scattered places, each looking in `diffuse samples` directions, and every pixel blends it from the
records near it that face its way.  Each record holds good for about as far as the things it looked out
at are away -- a long way in the open middle of a floor, a little way into a corner, where the light
changes faster -- and gives way smoothly to the next, so no seam shows where it does.  What a record
holds is the light arriving; each pixel's own color still takes its share of it, so a wood's grain or a
pattern's detail is as sharp as ever.

What is near, each pixel still looks for itself, in a sixteenth as many directions as a record (and
never fewer than 16): anything closer than twice the distance its records hold good for.  A record
cannot speak for that.  The floor beside a rug sees the rug's edge low on its horizon, while the floor
just under the edge sees nothing but rug, so a record lending the one's light to the other would lose
the dark line where the rug meets the floor -- and the dark where a chair leg stands on it, and the
red a rug throws on the skirting beside it.  Directions that meet nothing so near take the blended far
light instead of looking further.

| Setting | Default | What it does |
| --- | --- | --- |
| `diffuse cache` | off | Blend the first surface's bounced light from records worked out at scattered places. |
| `diffuse cache error` | 0.15 | How far the blend may stray, as a share of the light, between 0 and 1. |

**It trades grain for smoothness**, and for many more directions at the same cost.  There are thousands
of records rather than hundreds of thousands of pixels, so each can look in far more directions: a
couple of thousand is a usual `diffuse samples` with a cache, where a few hundred is a usual one without.
Too few shows not as grain but as blotches -- a slow wash of lighter and darker patches the size of the
records -- and more samples are the cure.  Blotches come first where a nook is lit mostly by something
small and bright across the room -- a lamp's pool on a wall, which only a few of a record's directions
find; the nook under a desk is the usual place to look, and a room lit that way may want several thousand
more.  (A glowing lampshade no longer does it: the glowing surfaces are a light, and each pixel looks at
them itself.)  A tight corner, where much
is near, shows a little grain instead, from the pixel's own look round it.  A smaller `diffuse cache error` holds each record good for
less far round it, which makes more of them and follows fine changes more closely.  The records are
worked out in passes over ever finer grids of the picture, each pass reading only what earlier ones set
down, so a picture with a cache comes out the same every time it is rendered.

### Caustics

Some light can't be found by looking from where it lands: the patch of sun a mirror throws on a wall,
the bright spot in a glass ball's shadow, the ring of light in the bottom of a cup.  A mirror or a lens
turned it on its way, so it came along no straight line, and a surface looking for its lamps along
straight lines never finds it.  Asked for, it is followed the other way, forward from the lamps:

```
context { caustics }
```

The renderer sends photons from each lamp at whatever in the scene mirrors or bends light -- smooth
mirrors, polished metal, glass and water -- and follows each through as many turns as it takes.  A
photon loses light exactly as a ray from the eye would: the mirror's share, Fresnel's share at each face
of glass, the filter's tint, the fade or the medium through the inside -- of glass it goes through, or of
water it lands in, so that a pool's floor is lit through the water over it, its red taken out on the way
down as the eye's is on the way back up.  A medium whose density varies is walked in sixteen steps, as a
shadow ray walks it, so a wisp of smoke takes only what the wisp holds.  Where a photon lands on something
matte it is kept, and a matte surface takes the light of the photons nearest it as it takes a lamp's.
Two million are sent unless the scene says otherwise:

```
context { caustics photons 8000000 }
```

| Setting | Default | What it does |
| --- | --- | --- |
| `caustics` | off | Follow light from the lamps through mirrors and glass to where it lands. |
| `caustics photons` | 2,000,000 | How many photons are sent. |

**Glass casts a real shadow.**  Without caustics, a shadow ray goes straight through glass, dimmed and
tinted, and a glass ball casts a faint gray shadow.  With them, glass that bends light stops a shadow
ray dead: all the light through it is the photons', gathered where the glass gathers it, so the ball's
shadow is dark, with the sun brought to a bright spot in it.  A flat pane is the exception worth
knowing.  Its two faces are parallel, so light leaves it going the way it came, and the old straight
line is exact -- and sharper and cheaper than photons.  Say so with
[`no caustics`](surfaces.md#no-caustics) on the pane.  Glass with no edges, which photons cannot be
aimed at (see below), lets a shadow ray through as it would without caustics.

**More photons, sharper caustics.**  Each place takes its light from the 200 photons nearest it, so where
they lie thick -- a focus -- they are gathered from a small area and the caustic is sharp, and where they
lie thin, from a wide one, and it is soft.  More photons sharpen every caustic; too few show as a soft,
mottled glow.  They are aimed at each thing that turns light, in proportion to how much light the lamps
bring it, and they are sent the same way every time, so a picture comes out the same.

Every light sends photons, and each photon sets off from a place of its own, picked anywhere on the
light rather than from among the few places the light is looked at from: a point light or a spotlight
from where it stands, a sun from its one direction, an area light from anywhere across its face, a sky
light from any direction of the sky -- for a photograph, picked by where its light is or evenly, in the
shares its samples are, so that a photographed sky's sun is gathered by a lens as any other sun is --
and a glowing volume that gives light from anywhere in its glow, so that a candle's flame throws its
light through the glass round it.  (Sent instead from the few dozen places a light is looked at from,
photons would be brought by a lens to as many points, a bright speck for each round its focus.)  Rough
mirrors and frosted glass turn them as they turn the eye's rays, facet by facet, and spread what they
gather into a soft glow; a soap film throws its own colors.  Anything without edges -- a plane used as
a mirror, an endless sea -- cannot be aimed at, and casts no caustics.

**In a [spectral](#spectral-light) render, glass that spreads colors splits its light into them.**  Each
photon that goes through glass with a `dispersion` (or a named `glass`) goes on as one of the bands the
render carries, bent by the glass's index at its own wavelength, so a prism in a beam throws a rainbow and
a cut stone its fire.  A render in red, green and blue bends every color alike, as it does for the eye's
rays, and the light through such glass lands as one.

**With [bounced light](#bounced-light) as well**, the photons carry everything the lights give a matte
surface by way of mirrors and glass, so a bounce that meets the sky or a glowing volume in a mirror
finds nothing there: it would be the same light counted twice.  A sky that is only a backdrop, with no
sky light, sends no photons, and a bounce still finds it.

### A Light Tree

```
context { light tree samples 16  split 0.25 }
```

A scene holding more than sixteen lights that fade holds them in a tree, so that each place looks at the
near ones in full and picks among the far ones rather than looking toward every one; `light tree` asks for
one however few there are, `samples` says how many picks a place takes and `split` how near a cluster must
be to be opened.  `no light tree` looks toward every light.  See [Many Lights](lights.md#many-lights).

### Denoising

```
context { denoise }
```

Much of what lights a picture is found by looking in a few directions picked at each place: the light bounced
off everything else, the sky through a window, a [tree of lamps](lights.md#many-lights)' picks, a rough surface's
reflection.  Each place's few looks land a little differently from its neighbor's, and the picture comes out
grainy, the grain going only as the square root of how many looks a place takes.  A denoiser smooths it out once
the picture is rendered:

![A room lit by bounced light, as rendered, smoothed by the filter, smoothed by Intel's denoiser, and looked for in a thousand directions](images/figures/context-denoising.png)

A room lit by its ceiling, which a lamp shines up at, so that every place sees only bounced light, looked for in
sixteen directions: as rendered (top left), then smoothed by the renderer's own filter (top right) and by Intel's
(bottom left), and beside them looked for in 1,024 directions (bottom right).  The render took a second, the
filter a fifth of one and Intel's a tenth; the thousand directions took thirty-one seconds, and still show a little
grain.  As rendered, the picture is sixteen levels in 255 from the thousand directions' on average; smoothed by
either, two or three, which is about as near as the thousand directions' own grain lets it be measured.  The scene
is [`docs/examples/context/denoising.igl`](examples/context/denoising.igl).

| Written | What smooths the picture |
| --- | --- |
| `denoise` | Intel's Open Image Denoise, if its `oidnDenoise` tool is on the path; the renderer's own filter if not, which a render says once. |
| `denoise intel` | Intel's, and a render that cannot find it is refused before it starts. |
| `denoise filter` | The renderer's own filter. |

`--denoise best`, `intel`, `filter` or `off` on the command line takes the place of what the scene says.

**Both are guided by what each pixel shows apart from the light on it**: the color of its surface, which way the
surface faces, and where it is.  Grain is smoothed out across a surface, and the smoothing stops where its color,
its facing or its place says the surface does -- at a pattern's edge, a corner, the outline of a thing against what
is behind it.  The guides are gathered through the same places in each pixel as its light was, and through a
smooth mirror or clear glass they are what it shows, so a reflection keeps its edges too.  Through a
[lens](cameras.md#depth-of-field) or an [open shutter](cameras.md#motion-blur) a pixel shows many things at once, and
they are gathered in 64 looks at the least, however few the camera's `blur samples`.  Gathering them costs a
look into the scene for each of those places and no lighting at all: on the
[festoon-lit quay](../gallery/Local/lights/a-quay-by-festoon-light.igl), anti-aliased at 480x360, ten seconds
against two minutes and a quarter of rendering, either denoiser's own work a fraction of a second of that.

- **Intel's** is a network trained on rendered pictures, the best denoiser freely to be had; it keeps fine
  detail -- lamps mirrored in a wet road, the grain of wood -- that a filter cannot tell from grain.  It runs on
  the processor in a second or two for a picture of this size.  On a Mac it is `brew install open-image-denoise`;
  elsewhere, its release from [openimagedenoise.github.io](https://openimagedenoise.github.io/), with
  `oidnDenoise` put on the path.  (An editor that runs the renderer may not see the path a terminal does.)
- **The renderer's own filter** smooths the light on each surface out across up to 32 pixels either way, keeping
  each pixel's light from mixing with another's that differs by more than the grain there, which keeps a shadow's
  edge and a lamp's glint in a mirror; it is quick and needs nothing installed, but it leaves blotches where the
  grain is heavy, and it smooths away faint light the grain drowns.

**A denoiser smooths only grain.**  What comes out the same from one pixel to the next is not grain, and stays.  Looked
at in the same few places from everywhere, an [area light](lights.md#area-lights) throws a soft shadow in layers, as
does [glowing stuff that gives light](surfaces.md#a-surface-that-gives-light), and a [sky light](lights.md#sky-lights)
outlines; and seen from the same few places on its lens, or at the same few instants, what a
[camera blurs](cameras.md#depth-of-field) is so many sharp pictures.  So in a picture that is to be denoised all of
these are varied from one point to the next, and leave grain instead.  The grain is smoothed before the lens's
[chromatic aberration](cameras.md#chromatic-aberration) and [glare](cameras.md#glare) spread the picture, so a lamp's
star is not taken for grain.  Each frame of an animation is smoothed alone, so what is left of the grain may move
from frame to frame.

### Color Depth and Grayscale

What reaches the image file, as opposed to what was rendered:

```
context {
    color depth 16
    grayscale
}
```

| Written | What it does |
| --- | --- |
| `color depth` | How many bits each channel gets in the file: `8` or `16`. |
| `grayscale` | Write the image without color. |

Eight bits is the default and is what a screen shows.  Sixteen is worth asking for when the
image is going to be worked on afterwards — graded, or stretched in contrast — because that is
where the banding an eight-bit file hides would start to show.  The PNG is written at the depth
asked for, so the file holds exactly the precision it was given rather than padding one into
the other.

A gray image is written in a gray container rather than as three equal channels, which is
smaller and says what it holds.  What is never written is a **palette**: a palette turns the
colors into indices into a table, and an image read back from one is not the image that was
written.

`-c`/`--bits-per-channel` and `--grayscale` on the command line still overrule what a scene
asks for; saying nothing leaves it alone.

### Spectral Light

Light is carried as red, green and blue unless a scene asks for it to be carried wavelength by
wavelength instead:

```
context {
    spectral
}
```

Three numbers are enough to say what color something is, but not what it does to light of
another color.  Two paints can look the same yellow under white light and quite different under a
sodium lamp, because one reflects a narrow band of yellow and the other a broad mix of red and
green that only adds up to yellow.  Carried as red, green and blue, light can only be multiplied
channel by channel, which treats every paint as if it were the broad kind.  Carried wavelength by
wavelength, colored light on colored surfaces, light through colored glass, and light through
colored fog or water come out as they physically would.

Nothing has to be written differently.  Colors are still written as colors, and each is turned
into the smoothest spectrum that is that color — a surface's never reflecting more than all the
light at any wavelength, and a dark one dark at all of them — so a scene under white light looks as
it always did.  The differences are
where light of one color meets a surface of another.  The physical sky is already worked out
wavelength by wavelength, and a spectral render takes it as it was worked out rather than as the
color it comes to.

It costs more: a fraction of a second to start, while the table that turns colors into spectra is
built, and then more per ray, since every ray carries thirty-two numbers rather than three.  Across
the gallery that came to a seventh more time in all; most scenes hardly notice, and those that
march light through thick media take about twice as long, every band needing its own reckoning of
what the medium lets through.

`--spectral` on the command line asks for it too.

### White Balance

A camera has to be told what white is, and so does this renderer.  Left alone, white is light of the
same strength at every wavelength, which is noon sunlight at about 5500 K — how a film balanced for
daylight sees.  Outdoors that is right.  Indoors it is not: a household bulb glows at about 2800 K, and
on daylight film a room lit by one comes out deeply orange.  That is a faithful photograph, and nothing
like what the room looks like to someone standing in it, whose eyes have adjusted to the lamps.

```
context {
    white balance 3400
}
```

**`white balance`** names the [temperature](lights.md#color-temperature) of a glow that should come out
white, and the whole picture is shifted to match, the way a photographer balances a camera for the
light in the room.  Balanced a little above the lamps themselves, as here, a lamp-lit room reads warm
rather than orange; balanced right at them, it reads neutral.  Everything else moves too, as it does in
a photograph: daylight through the windows of that room turns blue, and balanced for candlelight, a
candle's flame comes out white.

| Balance | Use |
| --- | --- |
| 2500 | Candlelight that still looks warm. |
| 3400 | A room lit by household bulbs, warm but not orange. |
| 5500 | Daylight — nearly the same as leaving it out. |

A balance may name a [lamp](lights.md#named-lamps) instead, whose light then comes out white — a camera
balanced for an office's fluorescent tubes, or for a street's new LEDs:

```
context {
    white balance 'neutral white LED'
}
```

The balance is applied to the finished picture, in red, green and blue and in a
[spectral](#spectral-light) render alike, so it costs nothing to render.  `--white-balance` on the
command line, a temperature, overrules what a scene asks for, a lamp included.

### Image Size

A scene may fix the size of the image it wants:

```
context {
    width 1200
    height 1200
}
```

That is useful when a scene only makes sense at a particular shape — cover art that wants to
be square, say, or a panorama that wants to be wide.  `gallery/challenge-book/cover.igl` asks
for `height 800` for exactly that reason.

Either dimension may be settled on its own, and the other falls back.  As with everything
here that the command line can also set, `-w` and `-h` win when they are given, this block is
consulted next, and 800 by 600 is the last resort — see
[How a setting is decided](getting-started.md#how-a-setting-is-decided).

### Animation

A scene that says how long it runs is an [animation](animation.md), rendered again for every frame:

```
context { animation length 2  rate 30 }               // two seconds, thirty frames a second
context { animation frames 144  rate 24  still 48 }   // or 144 frames, frame 48 its still
```

| Written | What it does |
| --- | --- |
| `animation length L` | Run for `L` seconds. |
| `animation frames N` | Run for `N` frames. |
| `rate R` | So many frames a second: 30 unless said.  `-r` on the command line overrules it. |
| `still S` | The frame that stands for the animation as a single picture: the first, frame 0, unless said. |

The length and the rate are worked out before anything else in the scene, since every frame's time
hangs on them, so they are numbers -- or arithmetic on the renderer's own names -- and not names the
scene sets.  See [Saying How Long](animation.md#saying-how-long) for the files an animation writes and
the command line's choice of frames.

### Gravity and Wind

What pushes a scene's [bodies](animation.md#bodies) and [swarms](animation.md#swarms) about:

```
context { gravity [0, -1.62, 0]  wind [4, 0, 1] }
```

| Setting | Default | What it does |
| --- | --- | --- |
| `gravity` | `[0, -9.81, 0]` | How things fall, in meters a second each second: the Earth's, downward, unless said.  The Moon's is 1.62. |
| `wind` | `[0, 0, 0]` | How the air moves, in meters a second, still unless said.  Every body, and every copy a swarm sets flying, is dragged toward moving with it, a light one more than a heavy one. |

Neither touches anything that is not a body or a swarm, and a thing put [`along`](animation.md#along-a-spline)
a spline and `banked` leans by the Earth's gravity whatever this says.

