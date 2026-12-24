"""Create an isolated import fixture from the exported FBX and check05.py samples."""
from pathlib import Path
import os
import json
import shutil
import hashlib
import struct

import numpy as np

here = Path(__file__).resolve().parent
out = Path(os.environ['UNITY_FIXTURE05']).resolve()
fbx = Path(os.environ['FBX05']).resolve()
source = json.loads(fbx.with_suffix('.json').read_text())
poses = np.load(os.environ['POSE_DATA05'])
skin = np.load(os.environ['COMPARE05'])
assert hashlib.sha256(fbx.read_bytes()).hexdigest() == source['fbx_sha256']
assert set(b['name'] for b in source['skeleton']) == set(poses['names'])
out.mkdir(exist_ok=False)
for folder in ('Assets/Editor', 'Packages', 'ProjectSettings'):
    (out / folder).mkdir(parents=True)
(out / 'Packages/manifest.json').write_text(json.dumps({'dependencies': {
    'com.unity.modules.animation': '1.0.0', 'com.unity.modules.jsonserialize': '1.0.0'}}))
(out / 'ProjectSettings/ProjectVersion.txt').write_text('m_EditorVersion: 6000.3.21f1\n')
shutil.copyfile(fbx, out / 'Assets/Arms05.fbx')
if os.getenv('PROBE05'):
    shutil.copyfile(os.environ['PROBE05'], out / 'Assets/BakeProbe05.fbx')
shutil.copyfile(here / 'CheckArms05.cs', out / 'Assets/Editor/CheckArms05.cs')
names = [b['name'] for b in source['skeleton']]
table = np.zeros((source['vertex_count'], len(names)), dtype='<f4')
table[:, [names.index(n) for n in source['weighted_groups']]] = skin['weights']
table.tofile(out / 'BindWeights.bin')
with (out / 'Reference.bin').open('xb') as f:
    def token(s):
        data = s.encode('ascii')
        assert len(data) < 128
        f.write(bytes([len(data)]) + data)

    def array(a):
        f.write(np.asarray(a, dtype='<f4').tobytes())

    f.write(struct.pack('<4i', len(source['skeleton']), len(poses['poses']),
                        source['vertex_count'], source['triangle_count']))
    order = []
    for b in source['skeleton']:
        order.append(poses['names'].tolist().index(b['name']))
        token(b['name'])
        token(b['path'])
        array(b['rest_matrix'])
    for key in poses['poses']:
        token(key)
        array(poses[key][order])
        array(poses[key + '_vertices'])
print('Created Unity import fixture', out)
