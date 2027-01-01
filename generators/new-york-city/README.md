# The city of the `manhattan` libraries

`Libraries/manhattan.igl` and `Libraries/upper-manhattan.igl` are Manhattan building by building, as it stands today
and as it stood in 1931.  They are far too long to have been written by hand: the scripts here make them, from New York
City's own records.  Change the scripts or the hand-written parts, never the libraries themselves.

    python3 make-libraries.py DATA

`DATA` is a folder of your own, outside the repository, with the records in it as laid out below.  It takes about two
and a half minutes, most of it reading the 3-D model and shaping the lots, and leaves the libraries in
`DATA/libraries/`.  The same records give the same files, byte for byte.  Look them over, then:

    cp DATA/libraries/*.igl ../../Libraries/
    cd ../.. && dotnet build && dotnet run -- libraries --install --overwrite

Naming steps after `DATA` runs those alone, over what earlier runs left in `DATA/made/`: `make-libraries.py DATA
manhattan upper-manhattan` is enough after a change to `parts/`.  `--help` lists them.

It wants Python 3.12 or later with NumPy, SciPy, Pillow and Matplotlib.

## The records

None of them are kept here: there are 2 GB of them, and they are the city's to give out.  `DATA/records/` holds:

| Name | What it is |
|---|---|
| `lower/*.json` | Building footprints: Manhattan, to latitude 40.77 |
| `east/*.json` | Building footprints: Brooklyn and Queens by the East River, over 100 feet |
| `south/*.json` | Building footprints: Brooklyn's shore south of that, over 100 feet |
| `upper/*.json` | Building footprints: the rest of Manhattan |
| `bronx/*.json` | Building footprints: the Bronx, over 60 feet |
| `boroughs.json` | The borough boundaries |
| `model/DA12_3D_Buildings_Merged.gml`, `model/DA13_...` | The 3-D building model of 2014, districts 12 and 13 |
| `harbor.json` | New Jersey's shore, and the harbor's |

**Building footprints** are NYC Open Data's [Building Footprints](https://data.cityofnewyork.us/resource/5zhs-2jue.json).
Every query asks for

    $select=the_geom,height_roof,ground_elevation,construction_year,bin,base_bbl,feature_code,name
    $order=bin,:id
    $limit=6000

and pages through what there is with `$offset` 0, 6000, 12000 and 18000, a file to a page, in order of name.  What
sets the folders apart is `$where`:

| Folder | `$where` |
|---|---|
| `lower` | `within_box(the_geom,40.77,-74.02,40.70,-73.965)` |
| `east` | `within_box(the_geom,40.77,-73.965,40.64,-73.90) AND height_roof > 100` |
| `south` | `within_box(the_geom,40.70,-74.05,40.60,-73.965) AND height_roof > 100` |
| `upper` | `starts_with(base_bbl,'1') AND NOT intersects(the_geom,'POLYGON((-74.02 40.70,-73.965 40.70,-73.965 40.77,-74.02 40.77,-74.02 40.70))')` |
| `bronx` | `starts_with(base_bbl,'2') AND height_roof > 60` |

**Borough boundaries** are its [Borough Boundaries](https://data.cityofnewyork.us/resource/gthc-hcne.json), all of them.

**The 3-D building model** is the city's
[NYC 3-D Building Model](https://s-media.nyc.gov/agencies/oti/DA_WISE_GML.zip) in CityGML, flown in 2014: a zip of
916 MB, of which two files are wanted, 614 and 618 MB unpacked.

**The harbor** is OpenStreetMap's, by way of the [Overpass API](https://overpass-api.de/api/interpreter), which answers
the query in `harbor.overpassql`.  It is (c) OpenStreetMap contributors, under the
[Open Database License](https://www.openstreetmap.org/copyright), and the libraries made with it must go on saying so:
their headers do.

The libraries as they stand were made from what these gave between December 24 and 26, 2026.  The city goes on
correcting its records, so newer ones will give a slightly different city.

## What does what

`city/` is the steps, in the order `make-libraries.py` runs them:

| Step | What it does |
|---|---|
| `records` | The footprints, as outlines in meters about the Empire State Building's tower |
| `model` | The roofs of the 3-D model, by building number |
| `lots`, `uptown-lots` | Every building: its outline from the records, its setbacks and slopes from the model where it has them, its year put right where the record's is known to be wrong |
| `styles` | The materials: eight tenements, eight prewar lofts and so on |
| `ground`, `over-the-river` | The land, in tiles at the height of what stands on it, Roosevelt Island and Mill Rock apart, since the streets glow at night and they do not; the taller buildings across the East River |
| `buildings`, `uptown-buildings` | The lots written out, what stood in 1931 apart from what came since, and the Chrysler Building by itself, so that a scene may stand the `new-york` library's on its lot |
| `infill`, `uptown-infill` | What stood in 1931 where something later stands: made up by rule, seeded |
| `piers-and-tanks`, `rims-and-units` | The piers of 1931, the water tanks, the parapets and machinery near the aerial views |
| `shores`, `uptown-shores` | New Jersey, Brooklyn, Queens and the Bronx as fields of low blocks; the Palisades |
| `central-park`, `uptown-ground` | Central Park's hills, lakes and trees; the ground and the other parks uptown |
| `manhattan`, `upper-manhattan` | Everything joined into one file each |

`city/frame.py`, `city/outlines.py` and `city/writing.py` are what they share.

`parts/` was written by hand and goes in as it stands: the crowns and spires the survey stops short of, the buildings of
1931 since pulled down, the bridges, the elevated railways, the squares, and the head and tail of each library.  The
squares' places are given twice, in `city/roofs.py` and `city/infill.py`; and Central Park's lakes and meadows, in
`city/central_park.py`, were read by eye off a map.
