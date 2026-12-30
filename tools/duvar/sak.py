import bpy,math,random,sys
from mathutils import Vector,Matrix,Euler,noise
W,H,SPP,OUT=int(sys.argv[1]),int(sys.argv[2]),int(sys.argv[3]),sys.argv[4]
random.seed(11); bpy.ops.wm.read_factory_settings(use_empty=True); sc=bpy.context.scene; col=sc.collection
def mat(name): m=bpy.data.materials.new(name); m.use_nodes=True; return m,m.node_tree.nodes,m.node_tree.links
# yaprak: ortasi acik, dibi koyu pembe, isigi geciren
def petal_mat(name,tip,base):
    m,n,l=mat(name); n.clear(); o=n.new('ShaderNodeOutputMaterial'); uv=n.new('ShaderNodeUVMap'); sep=n.new('ShaderNodeSeparateXYZ'); l.new(uv.outputs[0],sep.inputs[0])
    r=n.new('ShaderNodeValToRGB'); r.color_ramp.elements[0].color=(*base,1); r.color_ramp.elements[0].position=.03; r.color_ramp.elements[1].color=(*tip,1); r.color_ramp.elements[1].position=.62; l.new(sep.outputs[1],r.inputs[0])
    w=n.new('ShaderNodeTexWave'); w.inputs['Scale'].default_value=9; w.inputs['Distortion'].default_value=1.4; l.new(uv.outputs[0],w.inputs[0]); mx=n.new('ShaderNodeMixRGB'); mx.blend_type='MULTIPLY'; mx.inputs[0].default_value=.10; l.new(r.outputs[0],mx.inputs[1]); l.new(w.outputs[0],mx.inputs[2])
    d=n.new('ShaderNodeBsdfDiffuse'); t=n.new('ShaderNodeBsdfTranslucent'); g=n.new('ShaderNodeBsdfGlossy'); g.inputs['Roughness'].default_value=.45; l.new(mx.outputs[0],d.inputs[0]); l.new(mx.outputs[0],t.inputs[0]); a=n.new('ShaderNodeMixShader'); a.inputs[0].default_value=.48; l.new(d.outputs[0],a.inputs[1]); l.new(t.outputs[0],a.inputs[2]); b=n.new('ShaderNodeMixShader'); b.inputs[0].default_value=.035; l.new(a.outputs[0],b.inputs[1]); l.new(g.outputs[0],b.inputs[2]); l.new(b.outputs[0],o.inputs[0]); return m
def plain(name,c,rough=.6,bump=False):
    m,n,l=mat(name); p=n['Principled BSDF']; p.inputs['Base Color'].default_value=(*c,1); p.inputs['Roughness'].default_value=rough
    if bump:
        tc=n.new('ShaderNodeTexCoord'); mp=n.new('ShaderNodeMapping'); mp.inputs['Scale'].default_value=(9,9,9); t=n.new('ShaderNodeTexNoise'); t.inputs['Scale'].default_value=5; t.inputs['Detail'].default_value=9; l.new(tc.outputs['Object'],mp.inputs[0]); l.new(mp.outputs[0],t.inputs[0]); r=n.new('ShaderNodeValToRGB'); r.color_ramp.elements[0].color=(.022,.013,.012,1); r.color_ramp.elements[1].color=(.15,.095,.08,1); r.color_ramp.elements[0].position=.35; r.color_ramp.elements[1].position=.7; l.new(t.outputs[0],r.inputs[0]); l.new(r.outputs[0],p.inputs['Base Color']); b=n.new('ShaderNodeBump'); b.inputs['Strength'].default_value=.9; b.inputs['Distance'].default_value=.02; l.new(t.outputs[0],b.inputs['Height']); l.new(b.outputs[0],p.inputs['Normal'])
    return m
PM=[petal_mat('p1',(.93,.70,.775),(.78,.20,.36)),petal_mat('p2',(.95,.80,.85),(.83,.30,.45))]
YEL=plain('anter',(.86,.56,.12)); FIL=plain('filaman',(.93,.72,.76)); GRN=plain('sap',(.24,.085,.055)); BARK=plain('kabuk',(.08,.05,.045),.85,True); LEAF=plain('yaprakcik',(.16,.085,.035),.5)
def flower(seed,openness):
    random.seed(seed); V=[];F=[];U=[];MI=[]
    def tri(vs,fs,uv,mi):
        k=len(V); V.extend(vs); F.extend([tuple(i+k for i in f) for f in fs]); U.extend(uv); MI.extend([mi]*len(fs))
    nu,nv=11,13
    for p in range(5):
        a=p*72+random.uniform(-6,6); L=random.uniform(.94,1.08); wd=random.uniform(.44,.50); cup=openness+random.uniform(-.10,.12); vs=[];uv=[];tw=random.uniform(-.16,.16)
        for j in range(nv):
            t=j/(nv-1)
            for i in range(nu):
                s=i/(nu-1)*2-1; width=wd*math.sin(math.pi*min(1,(t*.86+.045)))**.72*(1.0 if t<.8 else 1.0); notch=.13*max(0,1-abs(s)*3.4)*max(0,(t-.72)/.28)**1.5
                x=s*width; y=.07+t*L-notch*L-.10*s*s*t*t; z=cup*(t**1.5)*.72+.17*s*s*t-.10*math.sin(t*3.1)+.045*noise.noise(Vector((s*1.9+p*7,t*2.6,seed*3.3)))+tw*s*t*.4+.020*math.sin(s*9+t*5+p)*t*t
                q=Matrix.Rotation(math.radians(a),3,'Z')@Vector((x,y,z+.012*p)); vs.append(q); uv.append((i/(nu-1),t))
        tri(vs,[(j*nu+i,j*nu+i+1,(j+1)*nu+i+1,(j+1)*nu+i) for j in range(nv-1) for i in range(nu-1)],uv,0)
    def tube(a,b,r,mi,seg=5,r2=None):
        d=(b-a).normalized(); s=d.orthogonal().normalized(); t=d.cross(s); vs=[]
        for e,c,rr in((0,a,r),(1,b,r2 or r)):
            for i in range(seg): an=i/seg*math.tau; vs.append(c+(s*math.cos(an)+t*math.sin(an))*rr)
        tri(vs,[(i,(i+1)%seg,(i+1)%seg+seg,i+seg) for i in range(seg)],[(0,.5)]*len(vs),mi)
    def ball(c,r,mi):
        vs=[c+Vector((math.sin(j/5*math.pi)*math.cos(i/6*math.tau),math.sin(j/5*math.pi)*math.sin(i/6*math.tau),math.cos(j/5*math.pi)))*r for j in range(6) for i in range(6)]; tri(vs,[(j*6+i,j*6+(i+1)%6,(j+1)*6+(i+1)%6,(j+1)*6+i) for j in range(5) for i in range(6)],[(0,.5)]*len(vs),mi)
    for i in range(24):
        an=random.uniform(0,math.tau); sp=random.uniform(.08,.46); ln=random.uniform(.36,.62); a=Vector((.045*math.cos(an),.045*math.sin(an),0)); b=Vector((sp*math.cos(an),sp*math.sin(an),ln)); m=(a+b)/2+Vector((math.cos(an),math.sin(an),0))*(-.03); tube(a,m,.0085,1,4); tube(m,b,.0075,1,4); ball(b,.030,2)
    tube(Vector((0,0,-.02)),Vector((0,0,.45)),.011,3); ball(Vector((0,0,.46)),.022,3); tube(Vector((0,0,.03)),Vector((0,0,-.26)),.095,3,8,.055); tube(Vector((0,0,-.26)),Vector((.10,.05,-1.25)),.030,3,6)
    me=bpy.data.meshes.new(f'f{seed}'); me.from_pydata(V,[],F); ul=me.uv_layers.new()
    for lo in me.loops: ul.data[lo.index].uv=U[lo.vertex_index]
    for i,f in enumerate(me.polygons): f.material_index=MI[i]; f.use_smooth=True
    for m in (PM[seed%2],FIL,YEL,GRN): me.materials.append(m)
    return me
FL=[flower(i,o) for i,o in enumerate([.18,.32,.45,.25,.7,.38])]; BUD=[flower(20+i,1.75) for i in range(2)]
def branch(pts,r0,r1):
    cu=bpy.data.curves.new('dal','CURVE'); cu.dimensions='3D'; cu.bevel_depth=1; cu.bevel_resolution=5; cu.resolution_u=6; s=cu.splines.new('NURBS'); s.points.add(len(pts)-1); s.use_endpoint_u=True; s.order_u=4
    for i,p in enumerate(pts): s.points[i].co=(*p,1); s.points[i].radius=(r0+(r1-r0)*i/(len(pts)-1))*random.uniform(.88,1.14)
    o=bpy.data.objects.new('dal',cu); cu.materials.append(BARK); col.objects.link(o)
def walk(a,d,L,n,cur,wig):
    p=[Vector(a)]; d=Vector(d).normalized()
    for i in range(n): d=(d+Vector(cur)/n+Vector([random.uniform(-wig,wig) for _ in range(3)])).normalized(); p.append(p[-1]+d*L/n)
    return p
def place(at,out,s,meshes):
    me=random.choice(meshes); o=bpy.data.objects.new('c',me); col.objects.link(o); q=out.normalized().to_track_quat('Z','Y'); M=q.to_matrix().to_4x4()@Matrix.Rotation(random.uniform(0,math.tau),4,'Z'); o.matrix_world=Matrix.Translation(at)@M@Matrix.Scale(s,4)@Matrix.Translation((-.10,-.05,1.25))
def cluster(at,ax,n,s,cam):
    for i in range(n):
        d=Vector([random.gauss(0,1) for _ in range(3)]).normalized(); d=(d+ (cam-at).normalized()*.75+Vector((0,0,.25))); place(at+Vector([random.uniform(-.03,.03) for _ in range(3)]),d,s*random.uniform(.86,1.12),FL if random.random()<.86 else BUD)
CAM=Vector((0,-7.2,0))
random.seed(5)
main=walk((-3.7,.25,.88),(1,.0,.10),4.7,13,(0,0,-.10),.12); branch(main,.075,.022)
subs=[(2,(.6,-.15,-.85),1.5),(5,(.55,.1,.8),.7),(5,(.75,-.2,-.7),1.7),(8,(.75,.1,.5),.8),(8,(.85,-.15,-.55),1.3),(11,(.8,0,-.4),.9)]
twigs=[main[2:]]
for i,d,L in subs: t=walk(main[i],d,L,8,(.35,0,.3),.17); branch(t,.026,.009); twigs.append(t[1:])
for t in twigs:
    for i,p in enumerate(t):
        if random.random()<(.55 if t is twigs[0] else .72): cluster(p,None,random.choice([1,2,2,3,3]),.185,CAM)
# arka plandaki bulanik agaclar
for k in range(9):
    y=random.uniform(5,17); x=random.uniform(-1.05,1.05)*(7+y)*.62; z=random.uniform(-1.0,1.0)*(7+y)*.32; t=walk((x,y,z),(random.choice([-1,1]),random.uniform(-.3,.3),random.uniform(-.3,.7)),random.uniform(4,7),10,(0,0,.2),.2); branch(t,.09,.03)
    for p in t:
        for j in range(4): cluster(p+Vector([random.uniform(-.6,.6) for _ in range(3)]),None,3,.33,CAM)
# gok: ust mavi, alt sicak
w=bpy.data.worlds.new('w'); sc.world=w; w.use_nodes=True; n,l=w.node_tree.nodes,w.node_tree.links; bg=n['Background']; tc=n.new('ShaderNodeTexCoord'); sp=n.new('ShaderNodeSeparateXYZ'); r=n.new('ShaderNodeValToRGB'); mr=n.new('ShaderNodeMapRange'); mr.inputs[1].default_value=-.35; mr.inputs[2].default_value=.45; l.new(tc.outputs['Generated'],sp.inputs[0]); l.new(sp.outputs[2],mr.inputs[0]); l.new(mr.outputs[0],r.inputs[0]); e=r.color_ramp.elements; e[0].color=(.80,.60,.62,1); e[1].color=(.16,.36,.74,1); m=e.new(.5); m.color=(.50,.62,.84,1); l.new(r.outputs[0],bg.inputs[0]); bg.inputs[1].default_value=.95
su=bpy.data.lights.new('g','SUN'); su.energy=4.2; su.angle=.02; su.color=(1,.89,.76); so=bpy.data.objects.new('g',su); so.rotation_euler=Euler((math.radians(-52),math.radians(-34),0)); col.objects.link(so)
cd=bpy.data.cameras.new('k'); cd.lens=46; cd.dof.use_dof=True; cd.dof.focus_distance=7.15; cd.dof.aperture_fstop=.28; cd.dof.aperture_blades=0; co=bpy.data.objects.new('k',cd); co.location=CAM; co.rotation_euler=(math.radians(90),0,0); col.objects.link(co); sc.camera=co
sc.render.engine='CYCLES'; c=sc.cycles; c.device='CPU'; c.samples=SPP; c.use_denoising=True; c.max_bounces=6; c.transmission_bounces=4; sc.render.resolution_x=W; sc.render.resolution_y=H; sc.view_settings.view_transform='AgX'; sc.view_settings.look='AgX - Medium High Contrast'; sc.view_settings.exposure=.62; sc.render.image_settings.file_format='PNG'; sc.render.filepath=OUT; bpy.ops.render.render(write_still=True)
