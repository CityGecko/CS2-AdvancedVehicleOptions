# Artwork

Preview image for Paradox Mods: `AdvancedVehicleOptions/Properties/Thumbnail.png` (1:1), a copy of `avo-evo-preview-2.png`.

Drawn with Microsoft Copilot (`AVO.png`), then edited:

    python -I neutralize-logo-2.py AVO.png avo-evo-preview-2.png

The mail logo on the white van is replaced by the word MAIL, the emblem on the police car's grille is removed (no real company's logo in the preview).

## First version (no longer used)

Made from `avo-evo-preview-original.webp` in three steps:

    python -I fix-transparent-border.py avo-evo-preview-original.webp avo-evo-preview.png
    python -I neutralize-logo.py avo-evo-preview.png avo-evo-preview.png   (run once, on the output of step 1)
    python -I make-square.py avo-evo-preview.png avo-evo-preview-square.png

1. The original has a partly transparent, premultiplied border that showed as white clouds; colours are restored and the border filled with the dark background.
2. The mail logo on the white van is replaced by the word MAIL in the logo's blue.
3. Square version: the whole 3:2 image in the middle, top and bottom filled with a background that continues the image edge.

`icon-vorlagen/` (local only, ignored by git): icons taken from the game as drawing templates. They belong to the game and must not be published.

`Screenshots/`: the screenshots for Paradox Mods (1920 × 1200, captions added by the author in Paint.net), in the order shown there. PublishConfiguration.xml points to them. `00-preview.jpg` is the preview image made wide for the first place:

    python -I make-wide.py ../AdvancedVehicleOptions/Properties/Thumbnail.png Screenshots/00-preview.jpg

