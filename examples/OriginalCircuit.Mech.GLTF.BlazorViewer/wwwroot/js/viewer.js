// A small three.js viewer driven from Blazor via JS module interop. It renders a glTF/GLB model
// produced by OriginalCircuit.Mech.GLTF.Step. Exposes init(element), loadModel(url) and dispose().

import * as THREE from 'three';
import { OrbitControls } from 'three/addons/controls/OrbitControls.js';
import { GLTFLoader } from 'three/addons/loaders/GLTFLoader.js';
import { RoomEnvironment } from 'three/addons/environments/RoomEnvironment.js';

let renderer, scene, camera, controls, container, currentModel, frameId, resizeObserver;

export function init(element) {
    container = element;
    const width = container.clientWidth || 800;
    const height = container.clientHeight || 520;

    renderer = new THREE.WebGLRenderer({ antialias: true });
    renderer.setPixelRatio(window.devicePixelRatio);
    renderer.setSize(width, height);
    container.appendChild(renderer.domElement);

    scene = new THREE.Scene();
    scene.background = new THREE.Color(0x1b1d27);

    // An indoor environment gives the metallic-roughness materials something to reflect.
    const pmrem = new THREE.PMREMGenerator(renderer);
    scene.environment = pmrem.fromScene(new RoomEnvironment(), 0.04).texture;

    camera = new THREE.PerspectiveCamera(45, width / height, 0.0001, 1000);
    camera.position.set(0.1, 0.1, 0.15);

    controls = new OrbitControls(camera, renderer.domElement);
    controls.enableDamping = true;
    controls.dampingFactor = 0.08;

    scene.add(new THREE.HemisphereLight(0xffffff, 0x404050, 1.0));
    const key = new THREE.DirectionalLight(0xffffff, 1.4);
    key.position.set(1, 2, 1.5);
    scene.add(key);

    resizeObserver = new ResizeObserver(onResize);
    resizeObserver.observe(container);

    animate();
}

export function loadModel(url) {
    new GLTFLoader().load(
        url,
        (gltf) => {
            if (currentModel) {
                scene.remove(currentModel);
                disposeObject(currentModel);
            }
            currentModel = gltf.scene;
            scene.add(currentModel);
            frameObject(currentModel);
        },
        undefined,
        (error) => console.error('Failed to load glTF model:', error));
}

export function dispose() {
    if (frameId) cancelAnimationFrame(frameId);
    if (resizeObserver) resizeObserver.disconnect();
    if (currentModel) disposeObject(currentModel);
    if (renderer) {
        renderer.dispose();
        renderer.domElement?.remove();
    }
    renderer = scene = camera = controls = container = currentModel = null;
}

function animate() {
    frameId = requestAnimationFrame(animate);
    controls.update();
    renderer.render(scene, camera);
}

function onResize() {
    if (!container || !renderer) return;
    const width = container.clientWidth;
    const height = container.clientHeight;
    if (width === 0 || height === 0) return;
    renderer.setSize(width, height);
    camera.aspect = width / height;
    camera.updateProjectionMatrix();
}

// Fits the camera and clipping planes to the model's bounding box.
function frameObject(object) {
    const box = new THREE.Box3().setFromObject(object);
    if (box.isEmpty()) return;

    const size = box.getSize(new THREE.Vector3());
    const center = box.getCenter(new THREE.Vector3());
    const maxDim = Math.max(size.x, size.y, size.z) || 1;

    controls.target.copy(center);
    camera.near = maxDim / 1000;
    camera.far = maxDim * 1000;
    camera.position.copy(center).add(new THREE.Vector3(maxDim * 1.6, maxDim * 1.2, maxDim * 1.6));
    camera.updateProjectionMatrix();
    controls.update();
}

function disposeObject(object) {
    object.traverse((child) => {
        if (child.geometry) child.geometry.dispose();
        if (child.material) {
            const materials = Array.isArray(child.material) ? child.material : [child.material];
            for (const material of materials) material.dispose();
        }
    });
}
