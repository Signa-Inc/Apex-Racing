# 2022 Porsche 911 GT3 (992) | Unity mesh audit

**56,566 triangles** across 22 mesh objects. This removes 76.0% of the supplied triangle count. The Blender mesh has 27,568 quads among 28,998 polygons (95.1%). The remaining triangles terminate loops, close small caps and form transition fans.

The Body objects use 32,456 triangles, above the approximate 28,000 allocation. Glass and wing use 3,188 more. The cabin including the steering wheel uses 5,202. Each wheel uses 3,686, or 3,930 including its separate fixed caliper.

## Rebuild and import

Run from this directory with Blender 5 and the supplied reference present.

    E:/Blender/blender.exe -b --factory-startup -t 6 --python build.py

Blender 5.2.2 LTS took 65.6 seconds through export and image comparison on this machine, excluding application startup. The script uses Blender Python, NumPy bundled with Blender and standard Python modules. No network or third-party assets are needed.

The source imports at 1/100 scale. The script measures selected surface groups with ray casts, then clears the reference scene. New station curves, aperture guides, profile sweeps and revolved sections determine the output topology. All shader inputs are constants. No source faces, UVs, decals or textures are exported.

The Blender scene uses metres, Z up, nose along negative Y. The left side is positive X looking forward from the driver seat. Front and rear axle Y coordinates are -1.199 m and +1.258 m. Wheel pivots are at hub centres and the tyre minima are at zero. Wheel and steering translations carry their pivots. Rotation and scale are applied. The GLB uses standard glTF Y up. Rotate the wheels about their local X axes and leave the calipers on the chassis.

The build reads back the GLB and compares every indexed triangle count with Blender. It checks all 36 primitives for normals, verifies the 14 material names and rejects image or texture entries. Multi-material parts such as wheels produce several primitives. Actual draw calls depend on the Unity importer and render pipeline. Unity performance and alpha sorting have not been tested.

## Exported inventory

| Object | Triangles | Material slots |
|---|---:|---|
| Body_Black | 12,688 | Black |
| Body_Chrome | 608 | Chrome |
| Body_Light | 368 | Light |
| Body_Mirror | 120 | Mirror |
| Body_Paint | 16,540 | Paint |
| Body_Rim | 1,680 | Rim |
| Body_Taillight | 452 | Taillight |
| Caliper_FL | 244 | Caliper |
| Caliper_FR | 244 | Caliper |
| Caliper_RL | 244 | Caliper |
| Caliper_RR | 244 | Caliper |
| Glass_Glass | 1,332 | Glass |
| Glass_GlassLight | 448 | GlassLight |
| Glass_GlassRed | 380 | GlassRed |
| Interior_Black | 1,890 | Black |
| Interior_Leather | 2,424 | Leather |
| SteeringWheel | 888 | Leather, Black |
| Wheel_FL | 3,686 | Tire, Rim, Disc, Black |
| Wheel_FR | 3,686 | Tire, Rim, Disc, Black |
| Wheel_RL | 3,686 | Tire, Rim, Disc, Black |
| Wheel_RR | 3,686 | Tire, Rim, Disc, Black |
| Wing | 1,028 | Paint, Black |
| **Total** | **56,566** | |

## Camera checks

Each row shows the reference on the left and rebuild on the right, with matching orthographic cameras. The four comparison sheets contain the two front views, two rear views, profile and plan, then headlamp, rear lamp and front wheel. Workbench used 1280 by 720 pixels and FXAA. Flat diagnostic colours replace the source shaders. Window transparency is previewed by mixing Workbench passes with and without glazing. The saved GLB has alpha-blended glass. [Striped reflection checks](work/compare_stripes.png) use the built-in horizontal reflection MatCap.

The table gives approximate projected outline differences in millimetres. For both directions, the first and last foreground pixel on each row and column are compared with the nearest boundary pixel in the opposite render. Background colour thresholding, occlusion and sampling affect the result. One pixel represents about 2.2 to 4.1 mm. This measures projections, not a 3D surface tolerance.

| View | Median mm | 90th percentile mm | 95th percentile mm | Max mm |
|---|---:|---:|---:|---:|
| front | 4.1 | 11.6 | 14.8 | 44.3 |
| face | 3.1 | 13.0 | 15.1 | 22.1 |
| rear | 4.1 | 12.3 | 17.0 | 24.6 |
| back | 3.1 | 13.0 | 15.1 | 22.6 |
| side | 0.0 | 11.6 | 14.8 | 29.6 |
| top | 0.0 | 8.2 | 12.3 | 25.9 |

## Iteration notes

1. The first bare shell showed missed rays at the lamp recesses and a deep dimple on the door. Limited those samples with section guides and rebuilt the side glazing rails.
2. The bumper openings stepped across the grid. Moved a complete column onto the intake edge and adjusted the reflector depth and fender returns.
3. Thin bonnet ridges broke into dots and a projected shut line crossed the rear lip. Pressed the bonnet surface itself and rerouted the rear detail.
4. With the window pass removed, paint intruded into the lights and the cabin mirror touched the windshield. Recessed the skin in the lamp plane and moved the mirror inboard.
5. The side marker broke across a crease. Smoothed the new shoulder vertices, shortened the marker and rebuilt the splitter return.
6. The outline check exposed narrow sills and a short deck lip. Widened the rockers, extended the ducktail, revised the mirror shells and shaped the diffuser.
7. The wing blade showed through the tilted fences. Matched the blade tips to the fence planes and closed the lower bumper returns.

8. The projected rear outline showed the outer fins hanging low. Raised the diffuser ramp, advanced each swan-neck support and added splash shields behind the lower lip returns.

## Remaining differences

The one-centimetre goal is not met everywhere. Local misses remain at the mirrors, wheel openings, spoiler, bumper corners and undertray. The lamp pockets, rear quarters and bumper transitions show less even reflections than the reference. The mesh is an assembly of open panel patches and overlapping trim. Narrow geometry strips represent shut lines on continuous skin. Doors and lids are not independently operable, and a few small junctions can show slivers at grazing angles.

The clear lamps use simplified reflectors, lens shapes and four separate light modules. The dark grille, diffuser, centre locks, disc perforations, seat bolsters, dash and switchgear are simplified. Brake holes are dark surface details. The floor is a low-detail closure. There is no tread lettering, branding, emissive animation, baked detail or texture shading.
