import struct,json
def export():
    sc.render.resolution_x=1280
    sc.render.resolution_y=720
    sc.render.resolution_percentage=100
    sc.unit_settings.system='METRIC'
    sc.unit_settings.scale_length=1
    bpy.context.preferences.filepaths.save_version=0
    sc.render.filepath='//work/render.png'
    sh=sc.display.shading
    sh.light='STUDIO';sh.studio_light='studio.sl';sh.color_type='MATERIAL'
    sh.show_cavity=True;sh.cavity_type='BOTH'
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type=='VIEW_3D':
                sp=area.spaces.active
                sp.shading.type='SOLID';sp.shading.color_type='MATERIAL'
                sp.shading.show_cavity=True;sp.shading.cavity_type='BOTH'
                sp.overlay.show_overlays=False
                sp.region_3d.view_distance=6.1
                sp.region_3d.view_location=(0,0,.59)
                sp.region_3d.view_rotation=Vector((-4.3,6,-2.29)).to_track_quat('-Z','Y')
    for o in sc.objects:
        assert o.type=='MESH' and o.data.has_custom_normals
        assert tuple(o.scale)==(1.,1.,1.) and not any(o.rotation_euler)
        if o.name.startswith('Wheel_'):
            assert abs(min(v.co.z for v in o.data.vertices)+o.location.z)<1e-6
            assert counts[o.name]+counts[o.name.replace('Wheel','Caliper')]<=5000
    assert sum(counts.values())<=70000 and len(palette)<=14
    bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath('car.blend'))
    bpy.ops.export_scene.gltf(filepath=os.path.abspath('car.glb'),export_format='GLB',export_normals=True,export_texcoords=False,export_tangents=False,export_materials='EXPORT',export_yup=True,export_cameras=False,export_lights=False)
    with open('car.glb','rb') as f:
        f.seek(12);size,tag=struct.unpack('<I4s',f.read(8))
        g=json.loads(f.read(size))
    assert all(not m.get('doubleSided',False) for m in g['materials'])
    assert all('TEXCOORD_0' not in p['attributes'] for mesh in g['meshes'] for p in mesh['primitives'])
    assert not g.get('textures') and not g.get('images')
    assert set(m['name'] for m in g['materials'])==set(palette)
    tris={}
    for node in g['nodes']:
        if 'mesh' not in node:continue
        mesh=g['meshes'][node['mesh']]
        assert all('NORMAL' in p['attributes'] for p in mesh['primitives'])
        tris[node['name']]=sum(g['accessors'][p['indices']]['count']//3 for p in mesh['primitives'])
    print('GLB CHECK',tris,sum(tris.values()),flush=True)
    assert tris==counts,(tris,counts)
    return g
gltf=export()

