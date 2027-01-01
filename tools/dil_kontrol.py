#!/usr/bin/env python3
"""Her Dil.T / Dil.F metninin DilEn.cs'te karsiligi var mi, {0} sayilari tutuyor mu, sarilmamis Turkce metin kaldi mi?"""
import re, sys, pathlib
kok = pathlib.Path(__file__).resolve().parent.parent
S = r'"((?:[^"\\]|\\.)*)"'
tablo = dict(re.findall(r'^\s*\[' + S + r'\] = ' + S + ',', (kok / 'DilEn.cs').read_text(encoding='utf-8'), re.M))
# bilerek Turkce kalanlar: klasor ve dosya adlari, gunluk, testler, uygulama adi eslesmeleri, yaziyla saat
SERBEST = {'DilEn.cs', 'SettingsIndex.cs', 'WallpaperTest.cs', 'Program.cs'}
IZIN = re.compile(r'Ekran (kayıtları|kaydı |görüntüsü )|Onaylanmad|çerçeve|^sıra$|Ayar dosyası|Fotoğraflar\||Ekran Alıntısı Aracı\||Türkçe|^ önce$|çeyrek|yarım|buçuk|geçiyor')
eksik, ciplak, yer = [], [], []
for f in sorted(kok.glob('*.cs')):
    if f.name in SERBEST: continue
    for n, l in enumerate(f.read_text(encoding='utf-8-sig').splitlines(), 1):
        if l.lstrip().startswith('//'): continue
        for m in re.finditer(r'Dil\.[TF]\(' + S + r'(\))?', l):
            if m[1] not in tablo and not re.match(r', "', l[m.end():]): eksik.append(f'{f.name}:{n} {m[1]}')
        for m in re.finditer(r'(?<!Dil\.T\()(?<!Dil\.F\()' + S, l):
            if re.search('[çğıöşüÇĞİÖŞÜ]', m[1]) and not IZIN.search(m[1]) and not (f.name == 'DesktopClock.cs' and re.search(r'Past|To =|Plain', l)): ciplak.append(f'{f.name}:{n} {m[1][:70]}')
yer = [k for k, v in tablo.items() if sorted(re.findall(r'\{\d[^}]*\}', k)) != sorted(re.findall(r'\{\d[^}]*\}', v))]
for ad, l in (('EKSIK', eksik), ('SARILMAMIS', ciplak), ('YER TUTUCU', yer)):
    for x in l: print(ad, x)
print(len(tablo), 'metin'); sys.exit(1 if eksik or yer else 0)
