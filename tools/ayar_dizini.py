#!/usr/bin/env python3
"""Ayarlar aramasinin dizinini PersonalizationCenter.cs'ten uretir (SettingsIndex.cs). Ayar ekleyince yeniden calistir; --kontrol: guncel mi?"""
import re, sys, pathlib
kok = pathlib.Path(__file__).resolve().parent.parent
src = (kok / 'PersonalizationCenter.cs').read_text(encoding='utf-8-sig')
SAYFA = dict(BuildDock='dock', BuildLock='kilit', LockBacks='kilit', BuildGame='oyun', BuildAreas='alan', BuildArea='alan', BuildTop='ust', TopRest='ust', CapsuleStyles='ust', TopParts='ust',
             BuildRun='calistir', RunFavs='calistir', BuildUpdate='guncelle', BuildPerf='performans', BuildStart='baslat', BuildWallpapers='duvar', BuildColors='renk', BuildOwn='tema', LiveWalls='duvar',
             BuildAnimations='animasyon', BuildPhone='telefon', BuildWidgets='bilesen', Clocks='bilesen')
S = r'(?:Dil\.T\()?"((?:[^"\\]|\\.)*)"\)?'
out, seen, page = [], set(), None
for line in src.splitlines():
    m = re.match(r'\s{8}(?:static )?\w[\w<>]* (\w+)\(', line)
    if m: page = SAYFA.get(m[1], page if m[1] not in ('Changed', 'SearchBox') else None)
    if not page: continue
    for t, d in re.findall(r'(?<![\w.])(?:Row|RowEl|Slider|Block|BlockEl|Group)\(' + S + r'(?:, ' + S + ')?', line):
        if not t or (page, t) in seen: continue
        seen.add((page, t)); out.append((page, t, d))
body = '\n'.join(f'            ("{p}", "{t}", "{d}"),' for p, t, d in out)
txt = f'''namespace FloatingDock
{{
    /// <summary>Ayarlar aramasinin dizini. Elle degistirme: tools/ayar_dizini.py uretir.</summary>
    static class SettingsIndex
    {{
        public static readonly (string page, string title, string desc)[] Items =
        {{
{body}
        }};
    }}
}}
'''
f = kok / 'SettingsIndex.cs'
if '--kontrol' in sys.argv: sys.exit(0 if f.exists() and f.read_text(encoding='utf-8') == txt else 'SettingsIndex.cs eski: tools/ayar_dizini.py calistir')
f.write_text(txt, encoding='utf-8'); print(len(out), 'ayar')
