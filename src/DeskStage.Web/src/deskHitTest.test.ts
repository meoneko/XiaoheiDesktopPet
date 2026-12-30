import { BoxGeometry, Group, Mesh, MeshBasicMaterial, PerspectiveCamera, Scene, type Object3D } from 'three';
import { describe, expect, it } from 'vitest';
import { hitZone } from './deskHitTest';

const box = (x: number, y: number, material = new MeshBasicMaterial()) => {
  const mesh = new Mesh(new BoxGeometry(1, 1, 1), material);
  mesh.position.set(x, y, 0);
  return mesh;
};

function sceneWith(...others: Object3D[]) {
  const scene = new Scene();
  const desk = new Group();
  desk.add(box(0, -1));
  const cat = box(0, 0.5);
  scene.add(desk, cat, ...others);
  const camera = new PerspectiveCamera(60, 1, 0.1, 100);
  camera.position.set(0, 0, 4);
  return { targets: { scene, camera, desk }, cat };
}

// Where a point of the z = 0.5 plane, the front of the boxes, lands on the canvas.
const reach = 3.5 * Math.tan(Math.PI / 6);
const at = (x: number, y: number) => [0.5 + x / reach / 2, 0.5 - y / reach / 2] as const;

describe('hit test', () => {
  it.each([
    ['the cat', 0, 0.5, 'cat'],
    ['the desk', 0, -1, 'desk'],
    ['the empty side', 1.7, 0.5, 'none'],
  ])('finds %s', (_name, x, y, zone) => {
    expect(hitZone(sceneWith().targets, ...at(x, y))).toBe(zone);
  });

  it.each([
    ['a contact shadow', { transparent: true, depthWrite: false }],
    ['a faded plate', { transparent: true, opacity: 0 }],
    ['an occluder', { colorWrite: false }],
    ['a hidden material', { visible: false }],
  ])('looks through %s', (_name, look) => {
    const { targets } = sceneWith(box(1.5, 0.5, new MeshBasicMaterial(look)));

    expect(hitZone(targets, ...at(1.5, 0.5))).toBe('none');
  });

  it('looks through what is not shown', () => {
    const hidden = new Group();
    hidden.add(box(1.5, 0.5));
    hidden.visible = false;

    expect(hitZone(sceneWith(hidden).targets, ...at(1.5, 0.5))).toBe('none');
  });

  it('follows a limb reshaped since the last question', () => {
    const limb = box(0, 2.5);
    limb.frustumCulled = false;
    const { targets } = sceneWith(limb);
    hitZone(targets, ...at(1.5, 0.5));

    limb.geometry.translate(1.5, -2, 0);

    expect(hitZone(targets, ...at(1.5, 0.5))).toBe('cat');
  });
});
