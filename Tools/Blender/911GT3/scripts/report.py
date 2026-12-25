# Read the actual saved scene and exported GLB inventory, never estimates.
total=sum(counts.values())
quads=sum(len(f.vertices)==4 for o in sc.objects for f in o.data.polygons)
polys=sum(len(o.data.polygons) for o in sc.objects)
prims=sum(len(m['primitives']) for m in gltf['meshes'])
panels=sum(t for n,t in counts.items() if n.startswith('Body_'))
cab=sum(t for n,t in counts.items() if n.startswith('Interior_') or n=='SteeringWheel')
with open('report.md','w',encoding='utf8') as file:
    def line(s=''):print(s,file=file)
    line('# 2022 Porsche 911 GT3 (992) | Unity mesh audit')
    line()
    line(f'**{total:,} triangles** across {len(counts)} mesh objects. This removes {100*(1-total/235721):.1f}% of the supplied triangle count. The Blender mesh has {quads:,} quads among {polys:,} polygons ({100*quads/polys:.1f}%). The front wing uses a constrained triangulation around the lamp and arch with normals evaluated from the loft.')
    line()
    line(f'The Body objects use {panels:,} triangles, including the lamp assemblies. Glass and wing use {total-panels-cab-sum(t for n,t in counts.items() if n.startswith(("Wheel_","Caliper_"))):,} more. The cabin including the steering wheel uses {cab:,}. Each wheel uses {counts["Wheel_FL"]:,}, or {counts["Wheel_FL"]+counts["Caliper_FL"]:,} including its separate fixed caliper.')
    line()
    line('## Rebuild and import')
    line()
    line('Run from this directory with Blender 5 and the supplied reference present.')
    line()
    line('    E:/Blender/blender.exe -b -t 4 --offline-mode --factory-startup --python build.py')
    line()
    line(f'Blender {bpy.app.version_string} took {time.time()-start:.1f} seconds through export and image comparison on this machine, excluding application startup. The build uses four Blender threads. This timing excludes measuring-reference renders when the cached switch is used. The script uses Blender Python, NumPy bundled with Blender and standard Python modules. No network or third-party assets are needed.')
    line()
    line('The source imports at 1/100 scale. The script measures selected surface groups with ray casts, then clears the reference scene. New station curves, aperture guides, profile sweeps and revolved sections determine the output topology. All shader inputs are constants. No source faces, UVs, decals or textures are exported.')
    line()
    line('The Blender scene uses metres, Z up, nose along negative Y. The left side is positive X looking forward from the driver seat. Front and rear axle Y coordinates are -1.199 m and +1.258 m. Wheel pivots are at hub centres and the tyre minima are at zero. Wheel and steering translations carry their pivots. Rotation and scale are applied. The GLB uses standard glTF Y up. Rotate the wheels about their local X axes and leave the calipers on the chassis.')
    line()
    line(f'The build reads back the GLB and compares every indexed triangle count with Blender. It checks all {prims} primitives for normals, verifies the 14 material names and rejects image or texture entries. Multi-material parts such as wheels produce several primitives. Actual draw calls depend on the Unity importer and render pipeline. Unity performance and alpha sorting have not been tested.')
    line()
    line('## Exported inventory')
    line()
    line('| Object | Triangles | Material slots |')
    line('|---|---:|---|')
    for n,t in sorted(counts.items()):
        line(f'| {n} | {t:,} | '+', '.join(m.name for m in sc.objects[n].data.materials)+' |')
    line(f'| **Total** | **{total:,}** | |')
    line()
    line('## Camera checks')
    line()
    line('Each comparison has the measuring reference on the left and the new mesh on the right. All views use 1280 x 720 Workbench renders with backface culling. The new car uses eight samples in the six main studio views. The remaining renders use FXAA. Detail rows show a front view at about one metre, outboard and overhead views, a horizontal reflection MatCap on the wing, the front wheel and the driver view. The lamp and driver views use perspective. The other views use orthographic projection.')
    line()
    line('Both cars use diagnostic colours without textures. The sheets blend glazed and unglazed renders to show the parts under the clear panels. These blends approximate transparency. They do not simulate refraction or Unity lighting. The lamp covers and projector lenses are separate curved surfaces within Glass_GlassLight.')
    line()
    line('The culling sheet shows low front and rear angles, head-on and profile views, both lamp assemblies from four directions, and oblique front and rear wheel views. All glazing is hidden to expose the opaque geometry against green. Exterior space and open window areas can show green. The covers themselves are visible in the studio passes, including [left grazing](work/new_skimL.png) and [right grazing](work/new_skimR.png).')
    line()
    line('The outline check samples the first and last foreground pixel on each row and column and measures the nearest outline pixel on the other car, in both directions. Values are in millimetres. Pixel size is about 2 to 4 mm. This projection test cannot measure surface error inside the silhouette.')
    line()
    line('| View | Median mm | 90th percentile mm | 95th percentile mm | Max mm |')
    line('|---|---:|---:|---:|---:|')
    for n,v in metrics.items():line('| '+n+' | '+' | '.join(f'{x:.1f}' for x in v)+' |')
    line()
    line("""## Round 2 inspection

The reference is on the left of each sheet. The right shows the rebuilt car at the same camera position and scale. The full front and rear sheets include straight and three-quarter views. The small details below have their own 1280 ? 720 views per car. The seat, brace and mirror views use a near clipping plane to see past intervening parts of the car.

| Area | Changes to the mesh | Remaining differences from the reference |
|---|---|---|
| 1. [Front bumper](compare_nose.png) | Replaced the rectangular colour cuts with a swept intake outline. A sloping side wall meets the painted corner, and a continuous rolled splitter turns back to the wheel opening. | The central mouth has tighter lower radii. The blade over the side intake is shorter and the corner has less of a pressed crease. |
| 2. [Side ducts](compare_duct.png) | Removed the intersecting guards and floating vane ends. The central recess and the two side throats now use separate depth profiles with dark backing. | The side throat has a smoother inner wall and less pronounced perimeter moulding. The studio highlight is stronger on one side. |
| 3. [Rear corner](compare_quarter.png) and [diffuser](compare_diffuser.png) | Replaced the corner blocks with descending painted returns, a recessed plate surround and a swept lower valance. Modelled three solid curved fins per side, two rolled pipe mouths with closed bores and a shaped recess around the pair. | The corner winglets are thinner and the fin roots simpler. The plate channel changes apparent width through the bend. The diffuser has a flatter underside and fewer moulded steps. |
| 4. [Tail lamps](compare_blade.png) | Removed the silver end ribs. The red lens and guide taper inside a dark pocket that terminates on the shoulder rail. | The guide is slightly taller in the middle. The smoked return has less internal detailing and a sharper outer taper. |
| 5. [Ducktail](compare_lip.png) and [cooling panel](compare_vents.png) | Constructed the lip from a folded section with a defined trailing edge and dark undercut. Both grille halves use the same rails and raised, individually profiled slats. | The slot ends are more angular, the lip has less overhang at the sides and the cooling grille sits higher at its lower edge. The wing supports are simplified. |
| 6. [Buckets](compare_seat.png) and [cage](compare_brace.png) | Built each seat back as a continuous two-sided shell with tapered head support, flared shoulders, bolsters and two through-openings with internal walls. A round main hoop carries crossed diagonal tubes and rear stays into the body. | The harness guides use rounded bars and the holes are more upright. The upholstery, cage joints and rear shelf are simpler. |
| 7. [Bonnet outlets](compare_slot.png) | Cut apertures into the bonnet grid. The throat starts on the same vertices as the paint. Removed the bright top-mounted strip and eased the longitudinal ridges into the crown. | The outer corners are less rounded and the recess has a simpler inner bevel. |
| 8. [Door](compare_door.png) and [bumper seams](compare_panel.png) | Projected spline paths onto the new skin and built 4 mm ribbons. The bumper seam follows the actual shared contour. | These are fixed surface strips. Grazing angles and pixel sampling change their apparent width. The junction near the forward bonnet corner is sharper. |
| 9. [Left mirror](compare_mirrorL.png) and [right mirror](compare_mirrorR.png) | Used matching planar glass, one Mirror material and symmetrically reflected normals. Both panes face rearward. | Reflection brightness still depends on view and lighting. The stalk section and housing curvature differ. |
| 10. [Wheel arch](compare_arch.png) | Rolled the arch inward into a continuous dark tub, closed the inboard wall and moved the front firewall clear of the wheel. | The lip is narrower than the reference and the liner has no moulded ribs or fasteners. |

## Checks and limitations

The first new pass showed exposed edges near the rear reflector and a flat-ended boot slot. The next pass exposed a break at the door sill and excess glare in the bonnet recess. Further passes adjusted the edge strips, fitted the recesses to the surrounding body and added inner returns after checking the low cameras on green.

The headlamp bowls, projectors, four individual light guides, wheel assemblies and plain raised shields retain the previous design. The front wings still use the same smooth loft and analytical normals with wider sampling away from the lamps. The reference has round auxiliary lights. The gauges are static and the brake faces are plain.

The [culling sheet](culling.png) tests opaque geometry without glazing. The build rejects enclosed green pixels in the eight lamp close-ups and the two oblique hub views. Window openings are intentionally exposed. These cameras cannot certify every viewing angle. Small isolated green flecks remain at silhouette edges in the wider views. The [reflection pass](compare_detail.png) shows changes in stripe spacing at the fender transitions. No Unity runtime, reflection probe or night lighting test was performed.
""")
