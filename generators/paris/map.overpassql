[out:json][timeout:180][maxsize:300000000][bbox:48.8440,2.3340,48.8620,2.3660];
(
  way[bridge]; way[highway]; way[barrier]; way[waterway]; way[natural]; way[leisure]; way[landuse]; way[man_made];
  way["building:part"]; relation["building:part"];
  way[building](48.8505,2.3440,48.8560,2.3540); relation[building](48.8505,2.3440,48.8560,2.3540);
  relation[natural=water]; relation[leisure]; relation[type=bridge];
  node[amenity](48.8505,2.3440,48.8560,2.3540); node[historic];
);
out body geom qt;
