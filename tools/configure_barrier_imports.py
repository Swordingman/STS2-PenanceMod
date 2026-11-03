"""Preserve emission RGB at alpha=0 during Godot texture import."""
from pathlib import Path
import sys

for root in map(Path,sys.argv[1:] or ['PenanceMod/effects/barriers/baked']):
    for file in root.glob('*.png.import'):
        text=file.read_text(encoding='utf8')
        changed=text.replace('process/fix_alpha_border=true','process/fix_alpha_border=false').replace('process/fix_alpha_border = true','process/fix_alpha_border = false')
        if changed!=text:file.write_text(changed,encoding='utf8')
        assert 'process/premult_alpha=true' not in changed, 'Native frames already contain premultiplied RGB'
    print('Configured premultiplied imports:',root)
