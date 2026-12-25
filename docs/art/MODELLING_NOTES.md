# Modelling notes: what we apply

Rules used by `Tools/Blender` (`hs.py`, `parts.py`, `pbrmats.py`, `bake.py`, one script per asset).

## Shape and detail
- Silhouette first. The frame must read in solid black, then functional components (guns, bridge, engines), then surface detail. [Kinnear & Kaplan 2010](https://cs.uwaterloo.ca/~csk/publications/Papers/kinnear_kaplan_2010.pdf)
- Split surfaces with T junctions, never with four-way crosses, and keep the split point away from the edges. Split strips longer than about 2.5:1 straight across. (`hs.tsplit`, same paper)
- In a machinery bay, place a minority of tall blocks first, then fill around them, then route pipes with few bends between the tall blocks. Blocks get one of six substitution rules (rows, lids, bolts, cylinders, trench, steps). (`parts.greebles`, `parts.cuboid`, same paper)
- Large details are mirrored, small ones may differ. (same paper)
- Detail goes into bounded bays (gun trench, stern deck, gaps between armour slabs); armour stays calm. Groups must look like assemblies, not scatter. [CG Master Academy](https://cgmasteracademy.com/blog/8-detail-oriented-steps-to-model-a-flashy-spaceship.html)
- Pipes and cables at joints between components, where they explain a connection. (same page)
- Never distribute greebles or panel lines evenly over the whole hull.

## Working with scripts
- Write numbers for size, budget and part list first; check them by script. [aaa-modeling skill](https://claudskills.com/skills/aaa-modeling/SKILL.md)
- Build from a parametric part library rather than from loose primitives. (same page)
- Render, look, name the faults, fix, repeat. Correct geometry is not the same as good design. [cc-blender-skill](https://cdn.jsdelivr.net/gh/roble3/cc-blender-skill@main/README.md)
- Compare with a reference in the same light every round, not with memory.
- We do not follow the advice in those pages to voxel-remesh and quad-remesh before baking: it destroys hard-surface edges.

## High to low
- Exaggerate chamfers and gaps so that they survive at texture resolution: at least two texels of the final map. [80.lv, hard-surface baking](https://80.lv/articles/best-practices-for-hard-surface-normal-map-baking)
- Triangulate before baking. Every hard edge is also a UV seam. (same page)
- Use a cage; do not inflate the meshes to fit. [Marmoset docs](https://docs.marmoset.co/?p=1383), [Blender manual](https://docs.blender.org/manual/en/5.1/render/cycles/baking.html)
- Bake group by group (each low part only sees its own high part) so that neighbours do not project on each other; occlusion still sees everything.
- Bake larger than needed and scale down, renormalise normals, then dilate. (80.lv)

## Materials
- The Bevel node gives rounded edges without extra geometry. Ambient occlusion with *Inside* gives convex edges, normal occlusion gives cavities. Pointiness depends on vertex density, so we do not use it. [80.lv, procedural wear](https://80.lv/articles/blender-guide-procedural-wear-from-a-to-z)
- Layers, bottom to top: bare metal, primer, paint, seams, grime, dust. Each has its own roughness.
- Break every mask with noise at another scale. Uniform wear on all edges looks like a filter.

## Learned from our own renders
- Panel lines with one weight and one colour look like brickwork. Use two weights, low contrast, and fade them in places.
- Tiny parts must be exempt from edge wear, or they turn into chrome.
- Bright bare-metal chips on large plates read as bird droppings. Keep chip metal darker than expected.
- Text needs strokes of about three texels. Below roughly 0.06 units on a 9-unit ship at 2048 it only becomes noise.
- A dark spine between lighter shoulders gives more depth from above than one hull grey.
- Blender's FBX "Apply Transform" option writes wrong rotations on grandchildren. We convert the axes ourselves (`bake.export`) and check the raw file (`fbxraw.py`).
- Paint under the team mask stays mid-grey (about 0.24 linear). Near white, the team colour washes out in sunlight.
- Edge wear comes from *Inside* occlusion, so plates thinner than its reach count as one big edge and lose all their paint. Make coloured fins and rings one solid that passes through, at least 0.08 thick.
- Window size sets the scale. The first station had windows three times the size of those on the ships and looked like a shed; at ship size, in more rows, the same shape reads as large.
- Far LODs: decimating the whole ship tears it apart, because its parts are separate closed shells. Give every part triangles by its visible area (area ^ 0.6), reduce each on its own, leave out the smallest, then remove hidden faces. Back faces fell from 10-20 % to under 1 %.
- Before exporting new LODs for existing textures, compare the UVs of LOD0 with the exported file. A small change in a script can move every UV island (`bake.py -- <module> geometry` refuses in that case).
- Many small deck tiles do not need chamfers in the game mesh; the normal map carries them. This halved the station triangles.
- Large round parts (engines) need about 44 triangles in LOD2 and 26 in LOD3, boxes at least 12; with less they collapse to pyramids (`round_min` in `bake.far_lod`).
- For a second design of a class, keep the one feature that names the class (long gun, claws, crane) and change everything that forms the outline: arms, pods, nacelles, an offset bridge.
- Build in a staging folder (`RTS_ART_OUT`) and copy finished assets with `publish.sh`, so that Unity never sees half an asset.
