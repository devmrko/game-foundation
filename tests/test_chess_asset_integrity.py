"""The imported CC0 chess set must match the reviewed official download."""
import hashlib
import json
from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[1] / 'games/chess_coach/art/polyhaven_chess'

class ChessAssetIntegrity(unittest.TestCase):
    def test_original_model_and_textures_match_source_lock(self):
        manifest = json.loads((ROOT / 'source-lock.json').read_text())
        self.assertEqual(manifest['license'], 'CC0-1.0')
        self.assertEqual(manifest['author'], 'Riley Queen')
        self.assertEqual(len(manifest['files']), 11)
        for name, source in manifest['files'].items():
            with self.subTest(name=name):
                self.assertTrue(source['url'].startswith('https://dl.polyhaven.org/'))
                data = (ROOT / name).read_bytes()
                self.assertEqual(len(data), source['bytes'])
                self.assertEqual(hashlib.md5(data).hexdigest(), source['md5'])
                self.assertEqual(hashlib.sha256(data).hexdigest(), source['sha256'])

    def test_gltf_has_local_complete_dependencies_and_individual_pieces(self):
        gltf = json.loads((ROOT / 'chess_set_1k.gltf').read_text())
        for resource in gltf['images'] + gltf['buffers']:
            uri = resource['uri']
            self.assertNotIn('://', uri)
            self.assertNotIn('..', Path(uri).parts)
            self.assertTrue((ROOT / uri).is_file())
        names = {node.get('name') for node in gltf['nodes']}
        self.assertIn('board', names)
        self.assertEqual(len([name for name in names if name.startswith('piece_')]), 32)

    def test_original_tenniel_images_match_the_reviewed_source_records(self):
        root = ROOT.parent / 'looking_glass'
        for item in json.loads((root / 'sources.json').read_text())['files']:
            self.assertIn('Public domain', item['rights'])
            data = (root / item['file']).read_bytes()
            self.assertEqual(len(data), item['bytes'])
            self.assertEqual(hashlib.sha256(data).hexdigest(), item['sha256'])
