import { Raycaster, Vector2, type Camera, type Material, type Mesh, type Object3D } from 'three';

export type HitZone = 'cat' | 'desk' | 'none';

export interface HitTargets {
  scene: Object3D;
  camera: Camera;
  desk: Object3D;
}

const FAINTEST_SOLID = 0.1;

// Contact shadows and see-through occluders are drawn without depth or color and must not take a click.
const isSeen = (material: Material) =>
  material.visible &&
  material.colorWrite &&
  !(material.transparent && (!material.depthWrite || material.opacity <= FAINTEST_SOLID));

const isSolidMesh = (object: Object3D): object is Mesh =>
  (object as Mesh).isMesh === true && [(object as Mesh).material].flat().some(isSeen);

const isPartOf = (object: Object3D | null, root: Object3D): boolean =>
  object !== null && (object === root || isPartOf(object.parent, root));

// x and y are fractions of the canvas, from its top left corner.
export function hitZone({ scene, camera, desk }: HitTargets, x: number, y: number): HitZone {
  scene.updateMatrixWorld();
  camera.updateMatrixWorld();
  const meshes: Mesh[] = [];
  scene.traverseVisible((object) => {
    if (!isSolidMesh(object)) {
      return;
    }
    // The arms, tail and body are reshaped every frame and opt out of culling; their cached bounds are stale.
    if (!object.frustumCulled) {
      object.geometry.boundingSphere = null;
      object.geometry.boundingBox = null;
    }
    meshes.push(object);
  });

  const raycaster = new Raycaster();
  raycaster.setFromCamera(new Vector2(x * 2 - 1, 1 - y * 2), camera);
  const [hit] = raycaster.intersectObjects(meshes, false);
  if (!hit) {
    return 'none';
  }
  return isPartOf(hit.object, desk) ? 'desk' : 'cat';
}
