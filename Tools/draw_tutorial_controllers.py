"""Draw original left-hand tutorial diagrams. The Unity card mirrors these for the right hand."""
from pathlib import Path
from PIL import Image, ImageDraw


def tile(profile, action):
    scale = 4
    image = Image.new("RGBA", (128 * scale, 128 * scale))
    draw = ImageDraw.Draw(image)
    ink, shell, face = "#293b46", "#c7d7d8", "#647c88"
    accent = "#ffbe55"

    def polygon(points, color):
        draw.polygon([(x * scale, y * scale) for x, y in points], fill=color)

    def oval(box, color, edge=None, width=1):
        draw.ellipse(tuple(v * scale for v in box), fill=color, outline=edge, width=width * scale)

    def key(name):
        return accent if action == name else ink

    if profile == "touch":
        oval((17, 8, 102, 72), None, shell, 7)
        oval((20, 11, 99, 69), None, face, 1)
    # Side view tilted toward the thumb deck. The two trigger silhouettes
    # are deliberately exposed along opposite edges of the handle.
    polygon([(44,49),(64,45),(83,57),(81,77),(68,109),(60,119),
             (49,121),(43,116),(44,102),(49,77),(39,66)], shell)
    polygon([(50,77),(54,79),(48,111),(52,117),(60,117),
             (55,120),(48,119),(45,114)], "#98b0b8")
    polygon([(40,48),(49,51),(51,61),(45,68),(36,66),(34,62)], key("trigger"))
    polygon([(70,72),(80,67),(81,75),(73,92),(68,95),(65,90)], key("grip"))
    oval((34,34,87,68), ink)
    oval((34,31,86,62), shell, face)
    oval((38,34,82,58), face)
    oval((42,36,58,49), key("stick"), ink)
    if profile != "generic":
        oval((65,36,75,45), key("secondary"))
        oval((60,46,70,55), ink)
    else:
        oval((62,39,73,50), key("secondary"))
    return image.resize((128,128), Image.Resampling.LANCZOS)


if __name__ == "__main__":
    atlas = Image.new("RGBA", (512,512))
    for row, profile in enumerate(("touch","plus","generic")):
        for col, action in enumerate(("grip","trigger","stick","secondary")):
            atlas.paste(tile(profile, action), (128 * col, 128 * row))
    atlas.save(Path(__file__).resolve().parents[1] / "Assets/Game/Art/Hands/Tutorial controls.png")
