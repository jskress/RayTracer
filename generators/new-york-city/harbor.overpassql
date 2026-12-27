[out:json][timeout:90][bbox:40.60,-74.16,40.85,-73.88];
(
  way["natural"="coastline"];
  way["man_made"="bridge"]["name"~"Brooklyn Bridge|Manhattan Bridge|Williamsburg Bridge|Queensboro|Ed Koch"];
  way["bridge"]["name"~"Brooklyn Bridge|Manhattan Bridge|Williamsburg Bridge|Queensboro|Ed Koch"]["highway"];
  relation["man_made"="bridge"]["name"~"Brooklyn Bridge|Manhattan Bridge|Williamsburg Bridge|Queensboro|Ed Koch"];
  way["bridge:support"];
);
out geom;
