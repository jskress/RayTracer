# The city of the `central-paris` library

`Libraries/central-paris.igl` is the middle of Paris building by building, as it stands today: the islands, the quays,
the bridges, and both banks for about two kilometers round Notre-Dame.  It is far too long to have been written by hand:
the scripts here make it, from public records.  Change the scripts or the hand-written parts, never the library itself.

    python3 make-library.py DATA

`DATA` is a folder of your own, outside the repository, with the records in it as laid out below.  The finished library
is left in `DATA/libraries/`.  The same records give the same file, byte for byte.  Look it over, then:

    cp DATA/libraries/central-paris.igl ../../Libraries/
    cd ../.. && dotnet build && dotnet run -- libraries --install --overwrite

Naming steps after `DATA` runs those alone, over what earlier runs left in `DATA/made/`: `make-library.py DATA
central-paris` is enough after a change to `parts/`.  `--help` lists them.

It wants Python 3.12 or later with NumPy and SciPy.

## The records

None of them are kept here: there are 244 MB of them, and they are their makers' to give out.  `DATA/records/` holds:

| Name | What it is |
|---|---|
| `batiment.json` | Buildings: outlines, the height of their walls, what they are roofed with |
| `surface_hydrographique.json` | The Seine |
| `lidar/MNS_<x>_<y>.bil`, `lidar/MNT_<x>_<y>.bil` | Heights every half meter, of what stands there and of the ground |
| `trees.csv` | The city's trees |
| `osm.json` | The bridges, among everything else on the map |

**Buildings and water** are IGN's [BD TOPO](https://geoservices.ign.fr/bdtopo), by way of its WFS at
`https://data.geopf.fr/wfs/ows`: `BDTOPO_V3:` and the file's name as `TYPENAMES`, `SRSNAME=EPSG:2154`,
`SORTBY=cleabs`, `OUTPUTFORMAT=application/json`, and `COUNT=5000` paged through with `STARTINDEX`.  A file is one list
of all its pages' `features`.  `BBOX` is `48.838,2.325,48.869,2.376,urn:ogc:def:crs:EPSG::4326`.

**Heights** are IGN's [LiDAR HD](https://geoservices.ign.fr/lidarhd), by way of its WMS at
`https://data.geopf.fr/wms-r`: the layers `IGNF_LIDAR-HD_MNS_ELEVATION.ELEVATIONGRIDCOVERAGE.LAMB93` and the same with
`MNT`, in `EPSG:2154`, a square kilometer at a time at `WIDTH=2000&HEIGHT=2000&FORMAT=image/x-bil;bits=32`.  A file is
named by its southwest corner: `MNS` for x of 651000, 652000 and 653000 by y of 6860000, 6861000 and 6862000, and `MNT`
for the same x by y of 6861000.

Both are IGN's, under the [Licence Ouverte 2.0](https://www.etalab.gouv.fr/licence-ouverte-open-licence/).

**The trees** are the City of Paris's [Les arbres](https://opendata.paris.fr/explore/dataset/les-arbres/), exported as
CSV where `in_bbox(geo_point_2d,48.8440,2.3340,48.8620,2.3660)`, under the
[Open Database License](https://opendatacommons.org/licenses/odbl/).

**The map** is OpenStreetMap's, by way of the [Overpass API](https://overpass-api.de/api/interpreter), which answers the
query in `map.overpassql`.  It is (c) OpenStreetMap contributors, under the
[Open Database License](https://www.openstreetmap.org/copyright).  The library made with these two must go on saying so:
its header does.

The library as it stands was made from what these gave on January 1, 2027.  The records go on being corrected, so newer
ones will give a slightly different city.

## What does what

`city/` is the steps, in the order `make-library.py` runs them:

| Step | What it does |
|---|---|
| `buildings` | Every building: its outline in meters about the cathedral's crossing, its walls' head from the records, its ridge from the lidar, and which of its walls it shares with a neighbor.  Notre-Dame, its sacristy and the huts of its works are left out |
| `roofs` | The shape of each roof, by rule: slopes, mansards, dormers and chimneys |
| `river` | The land as the Seine leaves it, the quays at their heights, the bridges |
| `trees` | Each tree where its record says, as tall as the lidar finds it |
| `central-paris` | Everything joined into one file |

`city/frame.py`, `city/outlines.py`, `city/walls.py` and `city/writing.py` are what they share.  A wall's height is
moved, by 1.35 m at the most, wherever its top would cut a row of windows through or stop right at its sills.

`parts/` was written by hand and goes in as it stands: what walls and roofs are made of, the bridges' arches, the
landmarks past the records' reach or too fine for them (the Eiffel Tower, Montmartre, the domes, the Tour Saint-Jacques,
the spire of the Sainte-Chapelle), and the head and tail of the library.
