# Carrera S | 991

69,756 triangles in 23 meshes and 14 materials. Each wheel has 3,682 triangles plus 216 in its fixed caliper. The car measures 4.380 m long, 1.976 m across the mirrors and 1.255 m high.

The Blender scene uses metres, Z up and -Y forward. The GLB uses the standard glTF Y-up conversion. Wheels are straight, centred on their axles at 328.25 mm, with 2.440 m between axles. SteeringWheel pivots at the rim centre. The exported index counts match Blender for every mesh. The GLB contains normals and single-sided materials with no images, UVs or textures.

## Review

1. Faired the wing sections after striped reflections exposed a ripple. Recessed the projector and closed the rear arch return.
2. Reshaped the marker, intake vanes and tail corner. Added the lower reflector bridge and trimmed the sill.
3. Matched the bumper boundaries, added returns to the shut lines and smoothed the rear quarter highlights.
4. Fitted the outer lamp seam to the aperture and tightened the sill closure. Reduced hidden geometry before the final export.
5. Checked both headlamps and wheel hubs again, then extended the rear bumper return across the arch joint. The top comparison guided the mirror sweep and side light detail. The inside door pads were lowered to clear the mirror bases.

Each comparison uses the original on the left and the new mesh on the right, with neutral material overrides on the original. The sheets blend covered and uncovered Workbench passes to show the glass interiors. All source frames are 1280 by 720. The green check removes all glass and enables backface culling, so green in the windows and outside the car is intentional. Both lamp bowls and the wheels were checked from grazing angles. The lens contact test found no intersection with the projector or guides.

## Differences

The reference wheels are steered and the reference has a sparse cabin. The new road seats, five instruments and controls are interpreted to fit the measured glass and seat envelope. The four light points and the ten paired spokes follow the brief. The lower intake corners, mirror necks, rear plate recess and louvre ends are simplified. A fine join is visible just behind the rear wheel at grazing angles. Badges and plates are blank. Tyres have a centre groove and the brake discs are plain grey. No Unity import or night lighting test was performed.

## Triangle counts from the GLB

| Object | Triangles |
| --- | ---: |
| Body_Paint | 21,066 |
| Body_Black | 12,008 |
| Glass_Glass | 1,636 |
| Body_Rim | 3,408 |
| Body_Chrome | 1,920 |
| Glass_GlassLight | 1,248 |
| Body_Mirror | 388 |
| Body_Light | 320 |
| Body_Taillight | 324 |
| Glass_GlassRed | 384 |
| Body_Mirrors | 572 |
| Wheel_FL | 3,682 |
| Wheel_FR | 3,682 |
| Caliper_FL | 216 |
| Caliper_FR | 216 |
| Wheel_RL | 3,682 |
| Wheel_RR | 3,682 |
| Caliper_RL | 216 |
| Caliper_RR | 216 |
| Interior_Leather | 2,808 |
| Interior_Black | 4,588 |
| SteeringWheel | 1,280 |
| Interior_Cluster | 2,214 |
| **Total** | **69,756** |

Rebuild offline from this directory with `E:/Blender/blender.exe -b -t 4 --factory-startup --python build.py`. Use `-- refs` to refresh only the reference views or `-- quick round5` for another review without exporting.
