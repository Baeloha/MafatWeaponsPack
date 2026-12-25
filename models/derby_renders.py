"""blender -b --factory-startup -P models/derby_renders.py -- OUTDIR : pictures of the Derby-LR for approval. No game models."""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
src = (Path(__file__).resolve().parent / 'caracal_renders.py').read_text().split('\nstart()')[0]
exec(src.replace('import caracal as pod', ''))  # start, shoot
import derby

start()
derby.build_missile()
shoot('1_whole.png', (3.4, 5.4, 1.5), (0, 0.05, -0.05), 46)
shoot('2_side.png', (12, 0, 0.3), (0, 0, 0), 78)
shoot('3_nose.png', (1.5, 3.9, 0.55), (0, 1.35, 0), 50)
