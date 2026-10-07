"""Builds the capture sandbox: a mirrored copy of the project with the capture harness and shims.

python prepare_sandbox.py <sandbox_dir>

Nothing here touches the real project. The copy gets its own product name, so its PlayerPrefs and
save files are separate from the game's.
"""
import os, re, shutil, subprocess, sys

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.abspath(os.path.join(HERE, '..', '..'))
SB = os.path.abspath(sys.argv[1])

# 1. mirror (Library is kept between runs so imports stay fast)
for d in ('Assets', 'Packages', 'ProjectSettings'):
    subprocess.run(['robocopy', os.path.join(PROJECT, d), os.path.join(SB, d), '/MIR', '/NFL', '/NDL', '/NJH', '/NP', '/R:1', '/W:1'])

# 2. a separate identity
ps = os.path.join(SB, 'ProjectSettings', 'ProjectSettings.asset')
s = open(ps, encoding='utf-8').read()
s = re.sub(r'^  companyName: .*$', '  companyName: Capture Sandbox', s, flags=re.M)
s = re.sub(r'^  productName: .*$', '  productName: Fruit Blast Capture', s, flags=re.M)
open(ps, 'w', encoding='utf-8', newline='').write(s)

# 3. no ripped sounds can reach a recording
for d in ('Candy Crush Audio', 'Mobile - Candy Crush Saga - Sound Effects', 'Mobile - Candy Crush Soda Saga - Sound Effects'):
    for p in (os.path.join(SB, 'Assets', 'Content', d), os.path.join(SB, 'Assets', 'Content', d + '.meta')):
        if os.path.isdir(p):
            shutil.rmtree(p)
        elif os.path.exists(p):
            os.remove(p)

# 4. the harness
dst = os.path.join(SB, 'Assets', 'TrailerCapture')
if os.path.isdir(dst):
    shutil.rmtree(dst)
shutil.copytree(os.path.join(HERE, 'unity'), dst)

scripts = os.path.join(SB, 'Assets', 'Scripts')


def edit(rel, fn):
    p = os.path.join(scripts, rel)
    raw = open(p, encoding='utf-8-sig').read()
    new = fn(raw)
    open(p, 'w', encoding='utf-8', newline='').write(new)


# 5. audio taps: every voice the game starts or stops is logged for the offline mix
for rel in ('External/AudioSystem.cs', 'External/AudioChannel.cs', 'Audio/Sfx.cs', 'Audio/MusicPlayer.cs'):
    edit(rel, lambda s: re.sub(r'(?<![\w.])((?:[A-Za-z_]\w*\.)*[A-Za-z_]\w*)\.Stop\(\);', r'{ TrailerAudioTap.Stopped(\1); \1.Stop(); }',
                               re.sub(r'(?<![\w.])((?:[A-Za-z_]\w*\.)*[A-Za-z_]\w*)\.Play\(\);', r'{ \1.Play(); TrailerAudioTap.Played(\1); }', s)))

# 6. one clock: unscaled time and real-time waits follow the fixed 60 fps capture step
for root, _, files in os.walk(scripts):
    if os.sep + 'Editor' in root:
        continue
    for f in files:
        if not f.endswith('.cs'):
            continue
        rel = os.path.relpath(os.path.join(root, f), scripts)
        edit(rel, lambda s: re.sub(r'Time\.unscaledTime\b', 'TrailerTime.Unscaled',
                                   s.replace('new WaitForSecondsRealtime(', 'new TrailerWaitUnscaled(')
                                    .replace('Time.realtimeSinceStartupAsDouble', '(double)Time.unscaledTime')
                                    .replace('Time.realtimeSinceStartup', 'Time.unscaledTime')
                                    .replace('Time.unscaledTimeAsDouble', 'TrailerTime.UnscaledAsDouble')
                                    .replace('Time.unscaledDeltaTime', 'TrailerTime.UnscaledDelta')))

# 7. the phone's screen size and safe area instead of the batch-mode window
SCREEN = ('System/BoardGraphic.cs', 'UI/Farm/MapScreen.cs', 'UI/Farm/FarmWidgets.Stand.cs', 'UI/Farm/FarmUiRoot.cs',
          'External/AdaptiveScreen.cs', 'External/ScalerAdaptive.cs', 'CanvasScaling/CanvasScalingSystem.cs',
          'External/MegaUtils.cs', 'External/TopSafeArea.cs')
for rel in SCREEN:
    edit(rel, lambda s: re.sub(r'\bScreen\.safeArea\b', '(TrailerRig.Instance != null ? TrailerRig.SafeArea : Screen.safeArea)',
                               re.sub(r'\bScreen\.height\b', '(TrailerRig.Instance != null ? TrailerRig.H : Screen.height)',
                                      re.sub(r'\bScreen\.width\b', '(TrailerRig.Instance != null ? TrailerRig.W : Screen.width)', s))))

# 8. the goal-fruit flyer mis-sizes under camera-space canvases: off while recording
edit('VFX/FruitFX/FruitHudFX.cs', lambda s: s.replace(
    '        public void FlyTarget(Vector3 worldFrom, Sprite sprite, float cellWorld, Color color)\n        {',
    '        public void FlyTarget(Vector3 worldFrom, Sprite sprite, float cellWorld, Color color)\n        {\n'
    '            if (TrailerRig.Instance != null) return;', 1).replace(
    '            c == null || c.renderMode == RenderMode.ScreenSpaceOverlay ? null : c.worldCamera;',
    '            c == null || c.rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : c.rootCanvas.worldCamera;'))
print('sandbox ready:', SB)
