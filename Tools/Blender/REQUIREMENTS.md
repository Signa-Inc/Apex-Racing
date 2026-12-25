# Rules for every remade car

The owner has played with the first two remakes and these remarks are binding for all cars.

- New geometry and clean topology. The reference model is for measuring only: do not copy, decimate or remesh its faces, do not use its textures.
- Realistic, never boxy or toy-like. Real volumes: flared arches, crowned roof and bonnet, rounded edges that catch light, tumblehome of the glass. Panels must be smooth: no dents, ripples or pinches, above all on the front wings and around the arches. Check with a striped studio reflection.
- Headlamps must look right close up: correct outline, depth, reflector or projector modules, bezel, clear cover. Each lamp sits in a closed opaque bowl. From no angle may the viewer see through a lamp into the body, the wheel arch or the road.
- Wheels the same: the barrel is closed behind the spokes, disc and caliper are visible, nothing else shines through. Both sides of every spoke exist.
- The game draws front faces only. All normals point outward, and thin sheets seen from both sides (arches, wing, inside of roof and pillars, bumper returns) get real thickness or a second face. Render checks with backface culling ON over a bright green background: no green may show through the body, lamps or wheels.
- Rear glass is real clear glass with the correct frame, slots or louvres, and something believable behind it (engine, shelf, seats).
- Badges: keep the familiar outline as a small plain raised plate, with no drawing, logo or letters. No lettering anywhere.
- Brake discs are plain grey metal. Calipers may be coloured.
- Cabin: dashboard, instruments with simple dials, seats, steering wheel (black unless the real one is not), mirror, roof lining. It is seen from the driver's seat.
- Budget: at most 70 000 triangles for the whole car including four wheels, at most 5 000 per wheel. At most 14 materials.
- Axes and units: metres, Z up, nose towards -Y, symmetrical about x=0, wheels touch z=0.
- Objects: Body_*, Glass_*, Interior_*, SteeringWheel (origin at the centre of the rim), Wing (only if it is a separate wing), Wheel_FL/FR/RL/RR (origin at the wheel centre), Caliper_FL/FR/RL/RR.
- Material names, exactly: Paint, Black, Glass, GlassLight, GlassRed, GlassOrange, Light, Taillight, Rim, RimDark, Tire, Disc, Caliper, Chrome, Leather, Mirror, Badge, Plate, Metal, Pipe. Light and Taillight glow in the game at night: use Light only for front lamps, never at the rear.
