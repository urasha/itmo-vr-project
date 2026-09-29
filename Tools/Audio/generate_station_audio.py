"""Original Last Signal sound design. Python 3 + numpy; no external recordings."""
from pathlib import Path
import wave
import numpy as np

RATE = 32000
OUT = Path(__file__).resolve().parents[2] / 'Assets/Game/Audio/Clips'
OUT.mkdir(parents=True, exist_ok=True)
rng = np.random.default_rng(1979)

def noise(n, low=80, high=2400):
    f = np.fft.rfftfreq(n, 1 / RATE)
    spectrum = np.fft.rfft(rng.normal(size=n))
    spectrum *= (1 - np.exp(-(f / low)**4)) * np.exp(-(f / high)**4)
    a = np.fft.irfft(spectrum, n)
    return a / max(np.std(a), 1e-6)

def save(name, a, peak=.55, loop=False):
    a = a - np.mean(a)
    if not loop:
        fade = min(int(.025 * RATE), len(a)//4)
        a[:fade] *= np.linspace(0, 1, fade)**2
        a[-fade:] *= np.linspace(1, 0, fade)**2
    a *= peak / max(np.max(np.abs(a)), 1e-6)
    with wave.open(str(OUT / (name + '.wav')), 'wb') as w:
        w.setparams((1, 2, RATE, len(a), 'NONE', 'not compressed'))
        w.writeframes((a * 32767).astype('<i2').tobytes())

def metal(name, duration, base, decay, peak=.5):
    t = np.arange(int(RATE * duration)) / RATE
    a = np.zeros(len(t))
    for i, ratio in enumerate([1, 1.47, 2.31, 3.79, 5.13]):
        a += np.sin(2*np.pi*base*ratio*t) * np.exp(-t*decay*(1+i*.35)) / (1+i)
    a += .3*noise(len(t), 100, 3500)*np.exp(-t*35)
    save(name, a, peak)

t = np.arange(RATE*8) / RATE
for name, faulty in [('Hum_Fault', True), ('Hum_Stable', False)]:
    a = .48*np.sin(2*np.pi*60*t) + .22*np.sin(2*np.pi*120*t) + .09*np.sin(2*np.pi*180*t)
    a += .045*noise(len(t), 60, 700)
    if faulty:
        a *= .72 + .18*np.sin(2*np.pi*.375*t) + .1*np.sin(2*np.pi*1.125*t)
        a += .04*np.sin(2*np.pi*91.5*t)
    save(name, a, .4, True)
save('Ventilation', noise(len(t), 100, 1600)*(.8+.07*np.sin(2*np.pi*.25*t)), .4, True)
t = np.arange(RATE*3) / RATE
save('Hull_Creak', (np.sin(2*np.pi*(95*t+9*t*t))+.4*np.sin(2*np.pi*(207*t+12*t*t))+.16*noise(len(t),90,1300))*np.sin(np.pi*t/3)**2*(.8+.2*np.sin(2*np.pi*7*t)), .45)
metal('Hull_Knock', 1.4, 137, 4, .45)
t = np.arange(int(RATE*1.8))/RATE
a = noise(len(t), 700, 4500)
envelope = sum(np.exp(-((t-p)/.055)**2) for p in [.18,.37,.68,1.1,1.24])
save('Electrical_Crackle', a*envelope, .4)
metal('Module_Grab', .22, 230, 25, .45)
metal('Module_Release', .26, 180, 22, .4)
for i, f in enumerate([156, 178, 203]):
    metal('Module_Impact_'+str(i+1), .65, f, 9, .6)
for i, f in enumerate([78, 88, 95]):
    metal('Deck_Step_'+str(i+1), .38, f, 19, .5)
t = np.arange(int(RATE*.6))/RATE
save('Socket_Reject', (np.sin(2*np.pi*210*t)+.3*np.sin(2*np.pi*315*t))*np.sin(np.pi*np.clip(t/.6,0,1))**2*(.6+.4*np.cos(2*np.pi*4*t)), .45)
metal('Socket_Lock', .8, 115, 7, .6)
t = np.arange(RATE*4)/RATE
env = np.sin(np.pi*t/4)**1.4
save('Power_Start', (np.sin(2*np.pi*(35*t+12*t*t))+.35*np.sin(2*np.pi*(70*t+24*t*t))+.18*noise(len(t),100,1400))*env, .5)
print(f'Generated {len(list(OUT.glob("*.wav")))} mono WAV clips in {OUT}')
