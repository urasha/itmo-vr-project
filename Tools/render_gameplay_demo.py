"""Encode actual Unity frames; mix project audio at cue frames logged by the capture."""
from pathlib import Path
import json
import subprocess

root = Path('Artifacts/GameplayDemo')
manifest = json.loads((root / 'manifest.json').read_text(encoding='utf-8'))
fps, frames = manifest['fps'], manifest['frames']
duration = frames / fps
cues = {c['name']: c['seconds'] for c in manifest['cues']}
assert len(list((root / 'Frames').glob('frame_*.jpg'))) == frames
assert all(k in cues for k in ['hands', 'console', 'send', 'sent', 'voice', 'credits'])
assert cues['send'] < cues['sent'] < cues['voice'] < cues['credits'] < duration
labels = {
    'intro': 'Последний сигнал — новые элементы прототипа',
    'hands': 'Новые инженерные перчатки',
    'console': 'Пульт аварийной связи',
    'send': 'Отправка сигнала бедствия',
    'voice': 'Ответ спасателей',
    'footer': 'Unity Editor · демонстрационное управление',
}
for key, value in labels.items():
    (root / (key + '.txt')).write_text(value, encoding='utf-8')
font = 'C\\:/Windows/Fonts/arial.ttf'
video = '[0:v]'
stages = [('intro', 0, cues['hands']-.15), ('hands', cues['hands'], cues['console']-.15),
          ('console', cues['console'], cues['send']-.15), ('send', cues['send'], cues['voice']-.15),
          ('voice', cues['voice'], cues['credits']-.15)]
filters = []
for i, (name, start, end) in enumerate(stages):
    tag = f'v{i}'
    filters.append(f"{video}drawtext=fontfile='{font}':textfile='{root.as_posix()}/{name}.txt':fontsize=30:fontcolor=white:box=1:boxcolor=black@0.55:boxborderw=12:x=40:y=35:enable='between(t,{start:.3f},{end:.3f})'[{tag}]")
    video = '[' + tag + ']'
filters.append(f"{video}drawtext=fontfile='{font}':textfile='{root.as_posix()}/footer.txt':fontsize=19:fontcolor=white@0.7:box=1:boxcolor=black@0.4:boxborderw=8:x=40:y=h-45[vout]")
ms = lambda k: round(cues[k] * 1000)
filters.extend([
    f'[1:a]volume=0.75,adelay={ms("voice")}:all=1[reply]',
    '[2:a]asplit=3[c0][c1][c2]',
    f'[c0]volume=0.45,adelay={ms("send")}:all=1[press]',
    f'[c1]volume=0.4,adelay={ms("sent")}:all=1[sent]',
    f'[c2]volume=0.35,adelay={ms("voice")}:all=1[received]',
    f'[3:a]atrim=duration={cues["sent"]-cues["send"]:.4f},asetpts=PTS-STARTPTS,volume=0.055,afade=t=in:d=0.1,afade=t=out:st={cues["sent"]-cues["send"]-.15:.4f}:d=0.15,adelay={ms("send")}:all=1[carrier]',
    f'[4:a]atrim=duration={duration:.4f},volume=0.07,afade=t=in:d=0.4,afade=t=out:st={cues["credits"]:.4f}:d=1.5[hum]',
    f'[5:a]atrim=duration={duration:.4f},volume=0.025,afade=t=out:st={cues["credits"]:.4f}:d=1.5[vent]',
    f'[reply][press][sent][received][carrier][hum][vent]amix=inputs=7:duration=longest:normalize=0,loudnorm=I=-16:TP=-1.5:LRA=9,atrim=duration={duration:.4f},aresample=48000[aout]',
])
filter_path = root / 'mix.ffscript'
filter_path.write_text(';\n'.join(filters), encoding='utf-8')
args = ['ffmpeg', '-hide_banner', '-y', '-framerate', str(fps), '-i', str(root/'Frames/frame_%05d.jpg'),
        '-i', 'Assets/Game/Audio/Clips/Rescue_Response_RU.wav', '-i', 'Assets/Game/Audio/Clips/Socket_Lock.wav',
        '-stream_loop', '-1', '-i', 'Assets/Game/Art/Antenna/Service tone.wav',
        '-stream_loop', '-1', '-i', 'Assets/Game/Audio/Clips/Hum_Stable.wav',
        '-stream_loop', '-1', '-i', 'Assets/Game/Audio/Clips/Ventilation.wav',
        '-filter_complex_script', str(filter_path), '-map', '[vout]', '-map', '[aout]',
        '-c:v', 'libx264', '-preset', 'medium', '-crf', '18', '-pix_fmt', 'yuv420p',
        '-c:a', 'aac', '-b:a', '192k', '-ac', '2', '-movflags', '+faststart',
        '-t', f'{duration:.6f}', str(root/'Last_Signal_Updated_Features.mp4')]
with (root/'encode.log').open('w', encoding='utf-8') as log:
    subprocess.run(args, stdout=log, stderr=subprocess.STDOUT, check=True)
print(json.dumps({'video': str(root/'Last_Signal_Updated_Features.mp4'), 'seconds': duration, 'cues': cues}, ensure_ascii=False))
