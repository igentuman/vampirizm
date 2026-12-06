"""Export this Blockbench ASCII FBX to Unity mesh JSON using Python 3's standard library.

Supports root-level translated meshes, direct face normals and per-corner UVs.
Bake rotations, scale and parent transforms in Blockbench before re-exporting.
"""

import hashlib
import json
import math
from pathlib import Path
import re


def require(condition, message):
    if not condition:
        raise ValueError(message)


def array(block, key, width):
    match = re.search(r'\b' + key + r': \*(\d+) \{\s*a: ([^}]+)', block)
    require(match is not None, f"Missing {key}")
    values = [float(v) for v in match[2].split(',')]
    require(len(values) == int(match[1]) and len(values) % width == 0, f"Invalid {key} length")
    require(all(math.isfinite(v) for v in values), f"Non-finite {key}")
    return [values[i:i+width] for i in range(0, len(values), width)]


def vector(block, key, default):
    match = re.search(r'P: "' + key + r'"[^\n]+', block)
    return [float(v) for v in match[0].split(',')[-3:]] if match else default


def export(source, target):
    text = source.read_text()
    require('Blockbench' in text, 'Expected a Blockbench ASCII FBX')
    for key, expected in [('UpAxis', 1), ('UpAxisSign', 1), ('CoordAxis', 0),
                          ('CoordAxisSign', 1), ('FrontAxis', 2), ('FrontAxisSign', 1),
                          ('UnitScaleFactor', 1)]:
        match = re.search(r'P: "' + key + r'"[^\n]+', text)
        require(match is not None and float(match[0].split(',')[-1]) == expected,
                f'Unsupported FBX {key}; expected Y-up centimetres')

    connections = {}
    for child, parent in re.findall(r'C: "OO",(\d+),(\d+)', text):
        connections.setdefault(child, []).append(parent)
    models = {}
    geometry = []
    for kind, ident, name, block in re.findall(
            r'\n\t(Model|Geometry): (\d+), "(?:Model|Geometry)::([^"]+)", "Mesh" \{(.*?)(?=\n\t\w+:|\n\})', text, re.S):
        if kind == 'Model':
            require(connections.get(ident) == ['0'], f'Bake parent transforms: {name}')
            require(vector(block, 'Lcl Rotation', [0, 0, 0]) == [0, 0, 0], f'Bake rotation: {name}')
            require(vector(block, 'Lcl Scaling', [1, 1, 1]) == [1, 1, 1], f'Bake scale: {name}')
            models[ident] = vector(block, 'Lcl Translation', [0, 0, 0])
        else:
            geometry.append((ident, name, block))

    data = dict(source_sha256=hashlib.sha256(source.read_bytes()).hexdigest(),
                vertices=[], normals=[], uv=[], triangles=[])
    for ident, name, block in geometry:
        parents = connections.get(ident, [])
        require(len(parents) == 1 and parents[0] in models, f'Missing model for {name}')
        translation = models[parents[0]]
        require(re.search(r'LayerElementNormal:.*?MappingInformationType: "ByPolygon"\s+ReferenceInformationType: "Direct"', block, re.S),
                f'Unsupported normals: {name}')
        require(re.search(r'LayerElementUV:.*?MappingInformationType: "ByPolygonVertex"\s+ReferenceInformationType: "Direct"', block, re.S),
                f'Unsupported UVs: {name}')
        positions = array(block, 'Vertices', 3)
        normals = array(block, 'Normals', 3)
        uv = array(block, 'UV', 2)
        indices = [v[0] for v in array(block, 'PolygonVertexIndex', 1)]
        require(len(uv) == len(indices), f'UV count differs from corners: {name}')
        face, face_number = [], 0
        for corner, encoded in enumerate(indices):
            require(encoded == int(encoded), f'Non-integer index: {name}')
            index = int(encoded) if encoded >= 0 else -int(encoded)-1
            require(0 <= index < len(positions), f'Invalid vertex index: {name}')
            face.append((index, corner))
            if encoded >= 0:
                continue
            require(len(face) >= 3 and face_number < len(normals), f'Invalid polygon: {name}')
            start = len(data['vertices']) // 3
            normal = normals[face_number]
            length = math.sqrt(sum(v*v for v in normal))
            require(length > 0, f'Zero normal: {name}')
            for index, uv_index in face:
                position = [(positions[index][i] + translation[i]) * .01 for i in range(3)]
                # Reflect Z and reverse winding for Unity's left-handed Y-up space.
                data['vertices'].extend(round(v, 7) for v in (position[0], position[1], -position[2]))
                data['normals'].extend(round(v / length, 7) for v in (normal[0], normal[1], -normal[2]))
                data['uv'].extend(round(v, 7) for v in uv[uv_index])
            # All source faces are convex; a fan preserves their UVs and hard edges.
            for offset in range(1, len(face)-1):
                data['triangles'].extend((start, start+offset+1, start+offset))
            face, face_number = [], face_number+1
        require(not face and face_number == len(normals), f'Incomplete faces or normals: {name}')

    count = len(data['vertices']) // 3
    require(0 < count <= 65535, f'Unsupported vertex count: {count}')
    target.parent.mkdir(parents=True, exist_ok=True)
    target.write_text(json.dumps(data, separators=(',', ':')) + '\n')
    print(f'{target.name}: {count} vertices, {len(data["triangles"]) // 3} triangles')


if __name__ == '__main__':
    authoring = Path(__file__).resolve().parent
    runtime = authoring.parents[1] / 'Vampirizm' / 'Assets' / 'BloodAltar'
    export(authoring / 'blood_altar.fbx', runtime / 'blood_altar.json')
