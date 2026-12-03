import * as T from '/vendor/three.module.js';

export function createScene(canvas) {
    const renderer = new T.WebGLRenderer({canvas, antialias:true});
    renderer.setPixelRatio(Math.min(devicePixelRatio, 2));
    renderer.shadowMap.enabled = true;
    renderer.shadowMap.type = T.PCFSoftShadowMap;
    const scene = new T.Scene(), camera = new T.PerspectiveCamera(58, 1, .035, 1500);
    scene.background = new T.Color(0xa6cde0);
    scene.fog = new T.FogExp2(0xb4d0d6, .006);
    scene.add(new T.HemisphereLight(0xfff7e6, 0x7d9879, 2));
    const sun = new T.DirectionalLight(0xffedc9, 2.8);
    sun.castShadow = true;
    Object.assign(sun.shadow.camera, {left:-4,right:4,top:4,bottom:-4,near:.1,far:110});
    sun.shadow.camera.updateProjectionMatrix();
    sun.shadow.mapSize.set(1024,1024);
    sun.shadow.normalBias = .006;
    scene.add(sun, sun.target);
    function mesh(geo, color, x,y,z, parent=scene) {
        const m = new T.Mesh(geo,new T.MeshStandardMaterial({color}));
        m.position.set(x,y,z); parent.add(m); m.receiveShadow = true; return m;
    }
    const ground = mesh(new T.PlaneGeometry(2600,2600),0x6d9169,0,0,0);
    ground.rotation.x = -Math.PI/2;
    const grid = new T.GridHelper(180, 90, 0x80967d, 0x7d9a77);
    grid.position.y=.002; scene.add(grid);
    mesh(new T.CylinderGeometry(2,2,.009,64),0x324952,0,0,0);
    const ring = mesh(new T.RingGeometry(1.47,1.52,80),0xd3c788,0,.006,0);
    ring.rotation.x = -Math.PI/2;
    for (const x of [-.42,.42]) mesh(new T.BoxGeometry(.13,.01,1.1),0xe2e1cd,x,.007,0);
    mesh(new T.BoxGeometry(.8,.01,.13),0xe2e1cd,0,.008,0);
    const hills = new T.Group(); scene.add(hills);
    for(let i=0;i<48;i++){
        const angle=i*2*Math.PI/48, h=24+18*Math.sin(i*7.9);
        mesh(new T.ConeGeometry(32,h,7),0x638d87,205*Math.sin(angle),h/2-3,205*Math.cos(angle),hills);
    }
    const body = new T.Group(); scene.add(body);
    mesh(new T.BoxGeometry(.21,.105,.31),0x20303a,0,0,0,body);
    mesh(new T.BoxGeometry(.17,.05,.09),0xff8e47,0,.032,-.135,body);
    const blades=[];
    for(const [x,z] of [[-.24,-.24],[.24,-.24],[.24,.24],[-.24,.24]]) {
        const arm=mesh(new T.BoxGeometry(.028,.03,Math.hypot(x,z)),0x39464a,x/2,0,z/2,body);
        arm.rotation.y=Math.atan2(x,z);
        mesh(new T.CylinderGeometry(.026,.028,.065,14),0x596875,x,.024,z,body);
        mesh(new T.BoxGeometry(.017,.12,.02),0x292f33,x*.74,-.065,z*.74,body);
        const blade=mesh(new T.SphereGeometry(1,16,6),z<0?0xeb854e:0x263e47,x,.066,z,body);
        blade.scale.set(.145,.006,.02); blades.push(blade);
    }
    body.traverse(m=>{if(m.isMesh)m.castShadow=true;});
    const point=new T.Vector3(), ahead=new T.Vector3(), offset=new T.Vector3(), rotation=new T.Quaternion();
    let target=null, last=performance.now(), initialized=false;
    return {
        update(s){target=s;},
        draw(now, mode, paused) {
            const dt=Math.max(0,Math.min(.1,(now-last)/1000)); last=now;
            if(target){
                const blend=initialized?1-Math.exp(-45*dt):1; initialized=true;
                body.position.lerp(point.fromArray(target.p),blend);
                body.quaternion.slerp(rotation.fromArray(target.q),blend);
                if(!paused) blades.forEach((b,i)=>b.rotation.y+=(i%2?1:-1)*Math.sqrt(target.motors[i])*dt*42);
            }
            const p=body.position;
            ahead.set(0,0,-1).applyQuaternion(body.quaternion);
            body.visible=mode!=='pilot';
            camera.up.set(0,1,0);
            if(mode==='pilot'){
                camera.position.copy(offset.set(0,.045,-.17).applyQuaternion(body.quaternion)).add(p);
                camera.quaternion.copy(body.quaternion);
            } else {
                if(mode==='top'){camera.position.copy(p);camera.position.y+=6;camera.up.set(0,0,-1);}
                else if(mode==='tower')camera.position.set(4,2,5);
                else {
                    ahead.y=0; ahead.normalize();
                    camera.position.copy(p).addScaledVector(ahead,-1.85);camera.position.y+=.8;
                }
                camera.lookAt(p);
            }
            ground.position.set(p.x,0,p.z); hills.position.set(p.x,0,p.z);
            sun.target.position.copy(p); sun.position.copy(p).add(offset.set(8,16,6));
            const w=canvas.clientWidth,h=canvas.clientHeight;
            if(canvas.width!==Math.floor(w*renderer.getPixelRatio()) || canvas.height!==Math.floor(h*renderer.getPixelRatio())){
                renderer.setSize(w,h,false);
            }
            camera.aspect=w/h;camera.updateProjectionMatrix();
            renderer.render(scene,camera);
        }
    };
}
