const $ = id => document.getElementById(id);
const response = await fetch('/labels');
if (!response.ok) throw new Error(`HTTP ${response.status}`);
const text = await response.json();
document.querySelectorAll('[data-t]').forEach(el => el.textContent = text[el.dataset.t]);
document.title = text.title;

let scene;
try {
    const {createScene} = await import('./scene.js');
    scene = createScene($('scene'));
} catch (error) {
    $('status').textContent = text.gpu;
    throw error;
}
const socket = new WebSocket(`${location.protocol==='https:'?'wss':'ws'}://${location.host}/sim`);
const cmd = {armed:false, paused:false, wind:false, reset:0};
const keys = new Set(), axes = {lift:0, yaw:0, pitch:0, roll:0};
const bindings = {lift:['KeyW','KeyS'],yaw:['KeyD','KeyA'],pitch:['ArrowUp','ArrowDown'],roll:['ArrowRight','ArrowLeft']};
const used = Object.values(bindings).flat();
const sticks = new Map();
function send() {
    if(socket.readyState!==WebSocket.OPEN)return;
    const input={...cmd};
    for(const [axis,[positive,negative]] of Object.entries(bindings))
        input[axis]=Math.max(-1,Math.min(1,axes[axis]+Number(keys.has(positive))-Number(keys.has(negative))));
    for(const [stick,[x,y]] of sticks) {
        const radius=stick.clientWidth*.35;
        stick.firstElementChild.style.transform=`translate(${input[x]*radius}px,${-input[y]*radius}px)`;
    }
    socket.send(JSON.stringify(input));
}
for(const [id,x,y] of [['left','yaw','lift'],['right','roll','pitch']]) {
    const stick=$(id); sticks.set(stick,[x,y]);
    let active=null;
    function move(e) {
        if(e.pointerId!==active)return;
        const r=stick.getBoundingClientRect();
        let dx=(e.clientX-r.left-r.width/2)/(r.width*.35), dy=(r.top+r.height/2-e.clientY)/(r.height*.35);
        const magnitude=Math.max(1,Math.hypot(dx,dy));
        axes[x]=dx/magnitude;axes[y]=dy/magnitude;send();
    }
    stick.onpointerdown=e=>{
        if(active!==null)return;
        active=e.pointerId;stick.setPointerCapture(active);move(e);
    };
    stick.onpointermove=move;
    stick.onlostpointercapture=()=>{active=null;axes[x]=axes[y]=0;send();};
}
function neutral(){
    keys.clear();
    for(const axis in axes)axes[axis]=0;
    send();
}
window.addEventListener('keydown',e=>{
    if(!used.includes(e.code)||e.target.matches('select')||e.ctrlKey||e.altKey||e.metaKey)return;
    e.preventDefault();keys.add(e.code);send();
});
window.addEventListener('keyup',e=>{if(keys.delete(e.code))send();});
window.addEventListener('blur',neutral);
document.addEventListener('visibilitychange',()=>{if(document.hidden)neutral();});
function status(){
    $('arm').textContent=text[cmd.armed?'cut':'arm'];
    $('pause').textContent=text[cmd.paused?'resume':'pause'];
    $('status').textContent=text[cmd.paused?'paused':cmd.armed?'live':'ready'];
}
$('arm').onclick=()=>{cmd.armed=!cmd.armed;status();send();};
$('pause').onclick=()=>{cmd.paused=!cmd.paused;status();neutral();};
$('reset').onclick=()=>{cmd.reset++;cmd.armed=cmd.paused=false;status();neutral();};
$('wind').onchange=e=>{cmd.wind=e.target.checked;send();};
$('camera').onchange=e=>e.target.blur();
let heartbeat;
socket.onopen=()=>{$('panel').disabled=false;status();send();heartbeat=setInterval(send,100);};
socket.onclose=()=>{clearInterval(heartbeat);$('panel').disabled=true;$('status').textContent=text.offline;};
socket.onmessage=e=>{
    const s=JSON.parse(e.data);scene.update(s);
    $('alt').textContent=Math.max(0,s.p[1]-.125).toFixed(1);
    $('speed').textContent=Math.hypot(s.v[0],s.v[2]).toFixed(1);
    $('climb').textContent=s.v[1].toFixed(1);
};
function frame(t){scene.draw(t,$('camera').value,cmd.paused);requestAnimationFrame(frame);}
requestAnimationFrame(frame);
