// Shows the new models and the runner holding each weapon, and prints where a weapon sits on the hand bone.
const { open } = require('./lib.cjs');
const S = (process.env.OUT || require('os').tmpdir()) + '/';
(async () => {
  const { b, p } = await open();
  console.log(await p.evaluate(async () => {
    const { THREE, model, runnerModel } = await import('./view.js');
    const { SkeletonUtils } = { SkeletonUtils: await import('three/addons/utils/SkeletonUtils.js') };
    const { GLTFLoader } = await import('three/addons/loaders/GLTFLoader.js');
    const { renderer, scene, camera } = editor.stage, out = {}, high = 300;
    renderer.setAnimationLoop(null);
    const floor = new THREE.Mesh(new THREE.BoxGeometry(60, 1, 60), new THREE.MeshStandardMaterial({ color: '#7ccb4b' }));
    floor.position.y = high - 0.5; floor.receiveShadow = true; scene.add(floor);
    editor.stage.light(new THREE.Vector3(0, high, 0));
    const rooms = window.rooms = { holds: new THREE.Group(), things: new THREE.Group() };
    for (const g of Object.values(rooms)) { g.position.y = high; scene.add(g); }
    const pose = (o, clips, name, t) => { const m = new THREE.AnimationMixer(o); m.clipAction(clips.find(c => c.name === name)).play(); m.setTime(t); o.updateMatrixWorld(true); };
    let x = 4.2;
    for (const [weapon, aim, act, t] of [['pistol', 'PistolAim', 'PistolShoot', 0.06], ['sniper', 'RifleAim', 'RifleShoot', 0.08], ['rope_spear', 'SpearAim', 'SpearThrow', 0.30]]) {
      for (const clip of [aim, act]) {
        const { scene: o, animations } = runnerModel(), hand = [];
        o.position.x = x; x -= 1.7; rooms.holds.add(o);
        pose(o, animations, aim, 0);
        o.traverse(n => { if (n.isBone && n.name === 'HandR') hand.push(n); });
        const w = model(weapon);
        w.position.copy(new THREE.Vector3(0, 0.09, 0).applyMatrix4(hand[0].matrixWorld));
        scene.add(w); hand[0].attach(w);
        if (clip === act) pose(o, animations, act, t);
        out[weapon] = { position: w.position.toArray().map(v => +v.toFixed(3)), quaternion: w.quaternion.toArray().map(v => +v.toFixed(4)) };
      }
    }
    const dog = await new GLTFLoader().loadAsync('models/dog.glb');
    x = 5;
    for (const [i, [clip, t]] of [['Idle', 0.3], ['Run', 0.1], ['Lunge', 0.25], ['Bark', 0.17], ['Scared', 0.2]].entries()) {
      const o = SkeletonUtils.clone(dog.scene);
      o.position.set(x -= 1.3, 0, 1.5); rooms.things.add(o); pose(o, dog.animations, clip, t);
      o.traverse(n => { if (n.isMesh) { n.castShadow = true; if (n.material.name === 'Coat') { n.material = n.material.clone(); n.material.color.set(['#b5713c', '#4a4a55', '#d9b382', '#8a8f9c', '#efe6d8'][i]); } } });
    }
    x = 5.6;
    for (const name of ['kennel', 'banana', 'freeze_ray', 'swapper', 'energy_drink', 'giant_fist', 'first_aid_kit', 'shield_bubble', 'smoke_bomb', 'balloons', 'air_horn', 'meteor']) {
      const m = model(name); m.position.set(x -= 1.05, name === 'kennel' ? 0 : name === 'meteor' ? 0.9 : 0.4, name === 'kennel' ? -1.5 : -0.5); rooms.things.add(m);
    }
    const cloud = model('storm_cloud'), bolt = model('lightning_bolt');
    cloud.position.set(0, 13, -14); bolt.position.set(-3, 0, -12); rooms.things.add(cloud, bolt);
    window.show = (name, from, to) => {
      for (const k in rooms) rooms[k].visible = k === name;
      camera.position.set(from[0], high + from[1], from[2]); camera.lookAt(to[0], high + to[1], to[2]); renderer.render(scene, camera);
    };
    out.dog = dog.animations.map(c => `${c.name} ${c.duration.toFixed(2)}s`).join(', ');
    show('holds', [3, 1.9, 8.5], [0, 0.9, 0]);
    return JSON.stringify(out, null, 1);
  }));
  await p.locator('canvas').first().screenshot({ path: S + 'art-holds.png' });
  await p.evaluate(() => show('things', [2, 3, 11], [0, 1.6, 0]));
  await p.locator('canvas').first().screenshot({ path: S + 'art-things.png' });
  await p.evaluate(() => show('things', [4, 2.5, 17], [0, 6, -10]));
  await p.locator('canvas').first().screenshot({ path: S + 'art-storm.png' });
  await b.close();
})().catch(e => { console.error(e); process.exit(1); });
