using System.Globalization;
using System.CommandLine;
using SvgCreator;
using SvgCreator.Cli;

var inputArgument = new Argument<FileInfo>("input")
{
    Description = "Image to convert (PNG, JPEG, WebP, GIF, BMP, ...).",
}.AcceptExistingOnly();

var outputOption = new Option<FileInfo?>("--output", "-o")
{
    Description = "Output SVG path. Defaults to the input path with an .svg extension.",
};

var modeOption = new Option<ExtractionMode>("--mode", "-m")
{
    Description = "Lines: find drawn lines by local contrast (coloured art). Threshold: everything darker than --threshold is ink (clean line art). Colors: trace flat colour regions, keeping the colours. Regions: Lines plus every area the lines enclose as its own filled region.",
    DefaultValueFactory = _ => SvgConversionOptions.Default.Mode,
};

var lineContrastOption = new Option<double>("--line-contrast", "-c")
{
    Description = "Lines mode: how much darker (0-255 levels) than its surroundings a pixel must be. Lower finds fainter lines.",
    DefaultValueFactory = _ => SvgConversionOptions.Default.LineContrast,
};

var weakLineContrastOption = new Option<double>("--weak-line-contrast")
{
    Description = "Lines mode: weaker contrast that continues a line started by --line-contrast, keeping fading lines closed. Equal to --line-contrast disables.",
    DefaultValueFactory = _ => SvgConversionOptions.Default.WeakLineContrast,
};

var lineSigmaOption = new Option<double>("--line-sigma")
{
    Description = "Lines mode: blur radius in pixels; raise for thick lines or high-resolution images.",
    DefaultValueFactory = _ => SvgConversionOptions.Default.LineSigma,
};

var colorContrastOption = new Option<double>("--color-contrast")
{
    Description = "Lines mode: colour difference (CIE ΔE, ignoring brightness) between two regions that makes their boundary a line, e.g. pink hair on pale skin. 0 disables.",
    DefaultValueFactory = _ => SvgConversionOptions.Default.ColorContrast,
};

var thresholdOption = new Option<int>("--threshold", "-t")
{
    Description = "Threshold mode: luminance (0-255) below which a pixel counts as ink.",
    DefaultValueFactory = _ => SvgConversionOptions.Default.Threshold,
};

var colorsOption = new Option<int>("--colors")
{
    Description = "Colors mode (and Regions with --split-colors): how many flat colours (2-256) the image is reduced to.",
    DefaultValueFactory = _ => SvgConversionOptions.Default.Colors,
};

var dropBackgroundOption = new Option<bool>("--drop-background")
{
    Description = "Colors and Regions modes: leave out the colour covering most of the image border, making a plain backdrop transparent.",
};

var splitColorsOption = new Option<bool>("--split-colors")
{
    Description = "Regions mode: also split enclosed areas where the colour changes (reduced to --colors colours), for colour borders without a drawn line.",
};

var centerlineOption = new Option<bool>("--centerline")
{
    Description = "Draw the ink as centreline strokes (one path per stroke, own width and id) instead of filled outlines: smaller, and strokes can be animated drawing on. Not for Colors mode.",
};

var compactOption = new Option<bool>("--compact")
{
    Description = "With --centerline: one path per stroke width (rounded to 0.5 px) instead of one per stroke. Much smaller, but strokes lose their ids.",
};

var minAreaOption = new Option<int>("--min-area")
{
    Description = "Discard ink specks with fewer pixels than this (Colors mode: merge colour specks into their surroundings).",
    DefaultValueFactory = _ => SvgConversionOptions.Default.MinComponentArea,
};

var toleranceOption = new Option<double>("--tolerance")
{
    Description = "Maximum curve-fitting error in pixels; larger gives fewer, smoother curves.",
    DefaultValueFactory = _ => SvgConversionOptions.Default.CurveTolerance,
};

var cornerAngleOption = new Option<double>("--corner-angle")
{
    Description = "Turns sharper than this angle in degrees (180 = straight) stay crisp corners.",
    DefaultValueFactory = _ => SvgConversionOptions.Default.CornerAngle,
};

var ellipsesOption = new Option<bool>("--ellipses")
{
    Description = "Write outlines that are circles or ellipses as native <circle>/<ellipse> shapes (use '--ellipses false' to keep curves).",
    DefaultValueFactory = _ => SvgConversionOptions.Default.DetectEllipses,
};

var styleOption = new Option<OutputStyle>("--style")
{
    Description = "Clean: crisp flat ink. Stamp: rubber-stamp impression (rough edges, worn ink) via a native SVG filter. Postmark: Stamp plus wavy cancellation lines over the circular frame (or a rectangular frame around the picture).",
    DefaultValueFactory = _ => SvgConversionOptions.Default.Style,
};

var stampSeedOption = new Option<int>("--stamp-seed")
{
    Description = "Stamp style: texture seed; change it for a differently worn impression.",
    DefaultValueFactory = _ => SvgConversionOptions.Default.StampSeed,
};

var inkColorOption = new Option<string>("--ink-color")
{
    Description = "Ink colour: hex (#c0392b), a CSS name (navy) or rgb()/hsl(). Ignored in Colors mode.",
    DefaultValueFactory = _ => SvgConversionOptions.Default.FillColor,
};

var rootCommand = new RootCommand("Convert an image into an SVG: line art (ink outlines) or, with --mode Colors, flat colour regions.")
{
    inputArgument,
    outputOption,
    modeOption,
    lineContrastOption,
    weakLineContrastOption,
    lineSigmaOption,
    colorContrastOption,
    thresholdOption,
    colorsOption,
    dropBackgroundOption,
    splitColorsOption,
    centerlineOption,
    compactOption,
    minAreaOption,
    toleranceOption,
    cornerAngleOption,
    ellipsesOption,
    styleOption,
    stampSeedOption,
    inkColorOption,
    StampCommand(),
    EnvelopeCommand(),
    MailCommand(),
    MapCommand(),
    NewsletterCommand(),
    ClockCommand(),
};

rootCommand.SetAction(async (parseResult, cancellationToken) =>
{
    var input = parseResult.GetRequiredValue(inputArgument);
    var output = parseResult.GetValue(outputOption) ?? new FileInfo(Path.ChangeExtension(input.FullName, ".svg"));
    var options = new SvgConversionOptions
    {
        Mode = parseResult.GetValue(modeOption),
        LineContrast = parseResult.GetValue(lineContrastOption),
        WeakLineContrast = parseResult.GetValue(weakLineContrastOption),
        LineSigma = parseResult.GetValue(lineSigmaOption),
        ColorContrast = parseResult.GetValue(colorContrastOption),
        Threshold = parseResult.GetValue(thresholdOption),
        Colors = parseResult.GetValue(colorsOption),
        DropBackground = parseResult.GetValue(dropBackgroundOption),
        SplitColors = parseResult.GetValue(splitColorsOption),
        Centerline = parseResult.GetValue(centerlineOption),
        Compact = parseResult.GetValue(compactOption),
        MinComponentArea = parseResult.GetValue(minAreaOption),
        CurveTolerance = parseResult.GetValue(toleranceOption),
        CornerAngle = parseResult.GetValue(cornerAngleOption),
        DetectEllipses = parseResult.GetValue(ellipsesOption),
        Style = parseResult.GetValue(styleOption),
        StampSeed = parseResult.GetValue(stampSeedOption),
        FillColor = parseResult.GetRequiredValue(inkColorOption),
    };

    return await WriteSvgAsync(input, output, stream => new SvgConverter().ConvertAsync(stream, options, cancellationToken), cancellationToken);
});

// Response files are off: with them on, any argument starting with @ is read as a file of more
// arguments, so a fee or caption such as "@50" or "@handle" failed with "Response file not found".
return await rootCommand.Parse(args, new ParserConfiguration { ResponseFileTokenReplacer = null }).InvokeAsync();

// The stamp is always printed clean, so it takes none of the tracing or style options.
static Command StampCommand()
{
    var input = new Argument<FileInfo>("input")
    {
        Description = "Image for the centre of the stamp, embedded unchanged (PNG, JPEG, WebP, GIF, BMP, ...).",
    }.AcceptExistingOnly();

    var output = new Option<FileInfo?>("--output", "-o")
    {
        Description = "Output SVG path. Defaults to the input path with an .svg extension.",
    };

    var country = new Option<string>("--country")
    {
        Description = "Country name, in the largest type.",
        Required = true,
    };

    var fee = new Option<string?>("--fee") { Description = "The fee, such as 50c or $1.20." };
    var caption = new Option<string?>("--caption") { Description = "A small caption describing the picture." };
    var countryCorner = new Option<StampCorner?>("--country-corner") { Description = "Where the country name goes (default TopLeft)." };
    var feeCorner = new Option<StampCorner?>("--fee-corner") { Description = "Where the fee goes (default TopRight)." };
    var captionCorner = new Option<StampCorner?>("--caption-corner") { Description = "Where the caption goes (default BottomLeft)." };
    var inkColor = new Option<string?>("--ink-color") { Description = "Colour of the text and the picture frame: hex (#7a1f1f), a CSS name (navy) or rgb()/hsl()." };

    var command = new Command("stamp", "Make a postage stamp: the image on perforated paper, with the country, fee and caption.")
    {
        input, output, country, fee, caption, countryCorner, feeCorner, captionCorner, inkColor,
    };

    command.SetAction(async (parseResult, cancellationToken) =>
    {
        var file = parseResult.GetRequiredValue(input);
        var defaults = new PostageStampOptions { Country = parseResult.GetRequiredValue(country) };
        var options = defaults with
        {
            Fee = parseResult.GetValue(fee),
            Caption = parseResult.GetValue(caption),
            CountryCorner = parseResult.GetValue(countryCorner) ?? defaults.CountryCorner,
            FeeCorner = parseResult.GetValue(feeCorner) ?? defaults.FeeCorner,
            CaptionCorner = parseResult.GetValue(captionCorner) ?? defaults.CaptionCorner,
            InkColor = parseResult.GetValue(inkColor) ?? defaults.InkColor,
        };

        var target = parseResult.GetValue(output) ?? new FileInfo(Path.ChangeExtension(file.FullName, ".svg"));
        return await WriteSvgAsync(file, target, stream => new PostageStampGenerator().CreateAsync(stream, options, cancellationToken), cancellationToken);
    });

    return command;
}

// The envelope is drawn, not converted, so it takes no input image.
static Command EnvelopeCommand()
{
    var defaults = new EnvelopeOptions();
    var output = new Option<FileInfo>("--output", "-o") { Description = "Output SVG path.", Required = true };
    var width = new Option<int>("--width") { Description = "Envelope width in pixels.", DefaultValueFactory = _ => defaults.Width };
    var height = new Option<int>("--height") { Description = "Envelope height in pixels.", DefaultValueFactory = _ => defaults.Height };
    var style = new Option<EnvelopeStyle>("--style") { Description = "Flat: crisp paper. Crumpled: seeded creases, irregular edges and paper grain.", DefaultValueFactory = _ => defaults.Style };
    var seed = new Option<int>("--seed") { Description = "Crumpled style: crease seed; change it for a differently crumpled envelope.", DefaultValueFactory = _ => defaults.Seed };
    var paperColor = new Option<string>("--paper-color") { Description = "Paper colour: hex, a CSS name or rgb()/hsl().", DefaultValueFactory = _ => defaults.PaperColor };
    var strapColor = new Option<string>("--strap-color") { Description = "Colour of every other strap (default airmail red).", DefaultValueFactory = _ => defaults.StrapColor };
    var alternateColor = new Option<string>("--alternate-strap-color") { Description = "Colour of the straps in between (default airmail blue).", DefaultValueFactory = _ => defaults.AlternateStrapColor };

    var command = new Command("envelope", "Make an airmail envelope: paper with a red and blue strap border, flat or crumpled.")
    {
        output, width, height, style, seed, paperColor, strapColor, alternateColor,
    };

    command.SetAction(async (parseResult, cancellationToken) =>
    {
        var target = parseResult.GetRequiredValue(output);
        try
        {
            var svg = new EnvelopeGenerator().Create(new EnvelopeOptions
            {
                Width = parseResult.GetValue(width),
                Height = parseResult.GetValue(height),
                Style = parseResult.GetValue(style),
                Seed = parseResult.GetValue(seed),
                PaperColor = parseResult.GetRequiredValue(paperColor),
                StrapColor = parseResult.GetRequiredValue(strapColor),
                AlternateStrapColor = parseResult.GetRequiredValue(alternateColor),
            });
            await File.WriteAllTextAsync(target.FullName, svg, cancellationToken);
            Console.WriteLine($"Wrote {target.FullName}");
            return 0;
        }
        catch (Exception ex) when (ex is ArgumentException or IOException)
        {
            await Console.Error.WriteLineAsync($"Error: {ex.Message}");
            return 1;
        }
    });

    return command;
}

// An envelope with an optional postage stamp and postmark. Flags are prefixed per piece so the
// pieces' options can't collide.
static Command MailCommand()
{
    var envelopeDefaults = new EnvelopeOptions();
    var output = new Option<FileInfo>("--output", "-o") { Description = "Output SVG path.", Required = true };

    var width = new Option<int>("--width") { Description = "Envelope width in pixels.", DefaultValueFactory = _ => envelopeDefaults.Width };
    var height = new Option<int>("--height") { Description = "Envelope height in pixels.", DefaultValueFactory = _ => envelopeDefaults.Height };
    var envelopeStyle = new Option<EnvelopeStyle>("--envelope-style") { Description = "Flat or Crumpled.", DefaultValueFactory = _ => envelopeDefaults.Style };
    var envelopeSeed = new Option<int>("--envelope-seed") { Description = "Crumpled envelope: crease seed.", DefaultValueFactory = _ => envelopeDefaults.Seed };
    var paperColor = new Option<string>("--paper-color") { Description = "Envelope paper colour.", DefaultValueFactory = _ => envelopeDefaults.PaperColor };

    var stampImage = new Option<FileInfo>("--stamp-image") { Description = "Image for the postage stamp, embedded unchanged. Needs --country." }.AcceptExistingOnly();
    var country = new Option<string?>("--country") { Description = "Postage stamp: country name." };
    var fee = new Option<string?>("--fee") { Description = "Postage stamp: the fee, such as 50c or $1.20." };
    var caption = new Option<string?>("--caption") { Description = "Postage stamp: a small caption." };
    var stampInk = new Option<string?>("--stamp-ink-color") { Description = "Postage stamp: colour of its text and frame." };

    var postmarkImage = new Option<FileInfo>("--postmark-image") { Description = "Image traced into the postmark; its circle becomes the ring over the stamp's left edge." }.AcceptExistingOnly();
    var postmarkColor = new Option<string>("--postmark-color") { Description = "Postmark ink colour.", DefaultValueFactory = _ => PostmarkPiece.DefaultOptions.FillColor };
    var postmarkSeed = new Option<int>("--postmark-seed") { Description = "Postmark: worn-ink texture seed.", DefaultValueFactory = _ => PostmarkPiece.DefaultOptions.StampSeed };
    var postmarkMode = new Option<ExtractionMode>("--postmark-mode") { Description = "Postmark tracing: Lines (coloured art) or Threshold (clean black-on-white).", DefaultValueFactory = _ => PostmarkPiece.DefaultOptions.Mode };

    var command = new Command("mail", "Compose an envelope with an optional postage stamp (top right) and postmark (over the stamp).")
    {
        output, width, height, envelopeStyle, envelopeSeed, paperColor,
        stampImage, country, fee, caption, stampInk,
        postmarkImage, postmarkColor, postmarkSeed, postmarkMode,
    };

    command.Validators.Add(result =>
    {
        if ((result.GetValue(stampImage) is null) != (result.GetValue(country) is null))
        {
            result.AddError("--stamp-image and --country go together: the postage stamp needs both.");
        }
    });

    command.SetAction(async (parseResult, cancellationToken) =>
    {
        var target = parseResult.GetRequiredValue(output);
        var envelope = envelopeDefaults with
        {
            Width = parseResult.GetValue(width),
            Height = parseResult.GetValue(height),
            Style = parseResult.GetValue(envelopeStyle),
            Seed = parseResult.GetValue(envelopeSeed),
            PaperColor = parseResult.GetRequiredValue(paperColor),
        };

        try
        {
            await using var stampStream = parseResult.GetValue(stampImage)?.OpenRead();
            await using var postmarkStream = parseResult.GetValue(postmarkImage)?.OpenRead();

            PostageStampPiece? stamp = null;
            if (stampStream is not null)
            {
                var stampOptions = new PostageStampOptions
                {
                    Country = parseResult.GetRequiredValue(country)!,
                    Fee = parseResult.GetValue(fee),
                    Caption = parseResult.GetValue(caption),
                };
                stamp = new PostageStampPiece(stampStream, stampOptions with { InkColor = parseResult.GetValue(stampInk) ?? stampOptions.InkColor });
            }

            var postmark = postmarkStream is null ? null : new PostmarkPiece(postmarkStream)
            {
                Options = PostmarkPiece.DefaultOptions with
                {
                    FillColor = parseResult.GetRequiredValue(postmarkColor),
                    StampSeed = parseResult.GetValue(postmarkSeed),
                    Mode = parseResult.GetValue(postmarkMode),
                },
            };

            var svg = await new MailPieceGenerator().CreateAsync(envelope, stamp, postmark, cancellationToken);
            await File.WriteAllTextAsync(target.FullName, svg, cancellationToken);
            Console.WriteLine($"Wrote {target.FullName}");
            return 0;
        }
        catch (Exception ex) when (ex is InvalidDataException or ArgumentException or IOException)
        {
            await Console.Error.WriteLineAsync($"Error: {ex.Message}");
            return 1;
        }
    });

    return command;
}

// A travel map from a JSON file of stops.
static Command MapCommand()
{
    var defaults = new TravelMapOptions();
    var input = new Argument<FileInfo>("stops")
    {
        Description = "JSON array of stops: sequence, name, latitude, longitude, and optionally time and description (an array of lines).",
    }.AcceptExistingOnly();
    var output = new Option<FileInfo>("--output", "-o") { Description = "Output SVG path.", Required = true };
    var width = new Option<int>("--width") { Description = "Map width in pixels.", DefaultValueFactory = _ => defaults.Width };
    var height = new Option<int>("--height") { Description = "Map height in pixels.", DefaultValueFactory = _ => defaults.Height };
    var background = new Option<string>("--background-color") { Description = "Background colour: hex, a CSS name or rgb()/hsl().", DefaultValueFactory = _ => defaults.BackgroundColor };
    var foreground = new Option<string>("--foreground-color") { Description = "Colour of the markers, arrows and text.", DefaultValueFactory = _ => defaults.ForegroundColor };
    var waypointColor = new Option<string>("--waypoint-color") { Description = "Colour of the waypoints' dots and names, setting them apart from the places.", DefaultValueFactory = _ => defaults.WaypointColor };
    var scale = new Option<double>("--scale") { Description = "Size of the text, markers and arrows, as a multiple of the default. They don't grow with the canvas, so a bigger canvas gives the stops more room.", DefaultValueFactory = _ => defaults.Scale };
    var route = new Option<TravelMapRoute>("--route") { Description = "Arrows: an arrow for each leg. Lines: a line without a head (the numbers give the direction). None: no route, markers only.", DefaultValueFactory = _ => defaults.Route };
    var breaks = new Option<TravelMapBreaks>("--breaks") { Description = "Auto: pull a far stop (an airport 40 km out) in towards the rest, with a dotted break labelled with the real distance. None: everything to scale.", DefaultValueFactory = _ => defaults.Breaks };
    var layout = new Option<TravelMapLayout>("--layout") { Description = "Labels: each stop's text beside its marker. Panel: names on the map, the full itinerary in a side panel. Names: names on the map and nothing more. Auto: Labels when they fit, else Panel. Metro: a metro map at 45° angles, rides badged with each stop's \"line\", walks dotted; text as Auto. Metro-panel: a metro map with the itinerary always in the panel. Metro-names: a metro map with names only.",
        DefaultValueFactory = _ => defaults.Layout,
        // Hyphens are allowed, so metro-panel reads as MetroPanel.
        CustomParser = result =>
        {
            var token = result.Tokens.Count > 0 ? result.Tokens[^1].Value : "";
            if (Enum.TryParse<TravelMapLayout>(token.Replace("-", ""), ignoreCase: true, out var value) && Enum.IsDefined(value) && !int.TryParse(token, out _))
            {
                return value;
            }

            result.AddError($"Unknown layout '{token}'. Use auto, labels, panel, names, metro, metro-panel or metro-names.");
            return default;
        },
    };

    var command = new Command("map", "Make a travel map: numbered stops at their real relative positions, joined by arrows in travel order, on a plain background.")
    {
        input, output, width, height, background, foreground, waypointColor, scale, route, breaks, layout,
    };

    command.SetAction(async (parseResult, cancellationToken) =>
    {
        var target = parseResult.GetRequiredValue(output);
        try
        {
            var stops = await TravelStopsJson.ReadAsync(parseResult.GetRequiredValue(input), cancellationToken);
            var svg = new TravelMapGenerator().Create(stops, new TravelMapOptions
            {
                Width = parseResult.GetValue(width),
                Height = parseResult.GetValue(height),
                BackgroundColor = parseResult.GetRequiredValue(background),
                ForegroundColor = parseResult.GetRequiredValue(foreground),
                WaypointColor = parseResult.GetRequiredValue(waypointColor),
                Scale = parseResult.GetValue(scale),
                Route = parseResult.GetValue(route),
                Breaks = parseResult.GetValue(breaks),
                Layout = parseResult.GetValue(layout),
            });
            await File.WriteAllTextAsync(target.FullName, svg, cancellationToken);
            Console.WriteLine($"Wrote {target.FullName}");
            return 0;
        }
        catch (Exception ex) when (ex is InvalidDataException or ArgumentException or IOException)
        {
            await Console.Error.WriteLineAsync($"Error: {ex.Message}");
            return 1;
        }
    });

    return command;
}

// A newsletter from a JSON file; the pictures it names are paths relative to that file.
static Command NewsletterCommand()
{
    var defaults = new NewsletterOptions();
    var input = new Argument<FileInfo>("newsletter")
    {
        Description = "JSON file: header, hero, intro, blocks, footer and theme. Picture paths, a map's stops file (\"stops\": \"stops-day1.json\") and a theme file (\"theme\": \"my-theme.json\") are relative to this file.",
    }.AcceptExistingOnly();
    var output = new Option<FileInfo>("--output", "-o") { Description = "Output SVG path.", Required = true };
    var width = new Option<int>("--width") { Description = "Width of the newsletter's column in pixels. Everything scales with it; the height follows the content.", DefaultValueFactory = _ => defaults.Width };
    var margin = new Option<int>("--margin") { Description = "Patterned backdrop around the column, in pixels. 0 for none.", DefaultValueFactory = _ => defaults.Margin };
    var density = new Option<double>("--image-density") { Description = "Pixels of each picture per pixel drawn: bigger pictures are scaled down before embedding. 0 embeds them unchanged.", DefaultValueFactory = _ => defaults.ImageDensity };
    var theme = new Option<string?>("--theme") { Description = $"Theme in place of the file's own: {string.Join(", ", NewsletterTheme.Names)}, or a theme JSON file. Default: the file's \"theme\", else starlight." };
    var layout = new Option<NewsletterLayout?>("--layout") { Description = "Layout in place of the file's own: column (one straight column, like an email) scrapbook (tilted pieces taped onto a notebook page, with doodles) or book (the scrapbook over an open book's two pages). Default: the file's \"layout\", else column." };
    var png = new Option<bool>("--png") { Description = "Also render each SVG to PNG beside it, with headless Chrome (or Chromium or Edge; CHROME_PATH picks one), so it looks as in a browser. A template's holes stay transparent." };
    var pngScale = new Option<double>("--png-scale") { Description = "PNG pixels per SVG pixel: 2 is sharp on high-density screens, 1 is smaller.", DefaultValueFactory = _ => 2 };
    var template = new Option<bool>("--template") { Description = "Also write a template next to the output (name-template.svg): the photos left out, with see-through holes in their place, to lay over photos like a frame." };

    var command = new Command("newsletter", "Make a newsletter: a header, hero and intro, then ribbons, text, picture cards, buttons, stats, callouts and travel maps in any order, and a footer.")
    {
        input, output, width, margin, density, theme, layout, template, png, pngScale,
    };

    // On the option, not the command: a command's validator sees 0 for an option left out, not its default.
    pngScale.Validators.Add(result =>
    {
        if (result.GetValueOrDefault<double>() is not (> 0 and <= 8))
        {
            result.AddError("--png-scale must be more than 0 and at most 8.");
        }
    });

    command.SetAction(async (parseResult, cancellationToken) =>
    {
        var file = parseResult.GetRequiredValue(input);
        var target = parseResult.GetRequiredValue(output);
        try
        {
            var newsletter = await NewsletterJson.ReadAsync(file, cancellationToken);
            var folder = file.DirectoryName!;
            var themeOverride = parseResult.GetValue(theme) is { } name ? await NewsletterJson.ReadThemeAsync(name, cancellationToken) : null;
            var options = new NewsletterOptions
            {
                Width = parseResult.GetValue(width),
                Margin = parseResult.GetValue(margin),
                ImageDensity = parseResult.GetValue(density),
                Theme = themeOverride,
                Layout = parseResult.GetValue(layout),
            };
            Task<Stream> Open(string name, CancellationToken ct) => Task.FromResult<Stream>(File.OpenRead(Path.Combine(folder, name)));

            var svg = await new NewsletterGenerator().CreateAsync(newsletter, options, Open, cancellationToken);
            await File.WriteAllTextAsync(target.FullName, svg, cancellationToken);
            Console.WriteLine($"Wrote {target.FullName}");
            var written = new List<(FileInfo File, bool Transparent)> { (target, false) };

            if (parseResult.GetValue(template))
            {
                var templateFile = new FileInfo(Path.Combine(target.DirectoryName!, $"{Path.GetFileNameWithoutExtension(target.Name)}-template{target.Extension}"));
                var templateSvg = await new NewsletterGenerator().CreateAsync(newsletter, options with { Template = true }, Open, cancellationToken);
                await File.WriteAllTextAsync(templateFile.FullName, templateSvg, cancellationToken);
                Console.WriteLine($"Wrote {templateFile.FullName}");
                written.Add((templateFile, true));
            }

            if (parseResult.GetValue(png))
            {
                var scale = parseResult.GetValue(pngScale);
                foreach (var (svgFile, transparent) in written)
                {
                    var (pngFile, used) = await ChromePng.WriteAsync(svgFile, scale, transparent, cancellationToken);
                    Console.WriteLine(used < scale
                        ? $"Wrote {pngFile} (at {used:0.##}×, not {scale:0.##}×: Chrome can't make a taller picture)"
                        : $"Wrote {pngFile}");
                }
            }

            return 0;
        }
        catch (Exception ex) when (ex is InvalidDataException or ArgumentException or IOException)
        {
            await Console.Error.WriteLineAsync($"Error: {ex.Message}");
            return 1;
        }
    });

    return command;
}

// The clock is drawn, not converted, so it takes no input image.
static Command ClockCommand()
{
    var defaults = new ClockOptions();
    var output = new Option<FileInfo>("--output", "-o") { Description = "Output SVG path.", Required = true };
    var width = new Option<int>("--width") { Description = "Canvas width in pixels.", DefaultValueFactory = _ => defaults.Width };
    var height = new Option<int>("--height") { Description = "Canvas height in pixels.", DefaultValueFactory = _ => defaults.Height };
    var time = new Option<string>("--time")
    {
        Description = "The time the hands show, H:mm:ss (24-hour is fine). A page script can turn the hands later by their ids: hour-hand, minute-hand, second-hand.",
        DefaultValueFactory = _ => defaults.Time.ToString("H:mm:ss", CultureInfo.InvariantCulture),
    };
    var backgroundColor = new Option<string>("--background-color") { Description = "Background colour: hex, a CSS name or rgb()/hsl().", DefaultValueFactory = _ => defaults.BackgroundColor };
    var dialColor = new Option<string>("--dial-color") { Description = "Colour of the numerals and minute dots.", DefaultValueFactory = _ => defaults.DialColor };
    var faceColor = new Option<string>("--face-color") { Description = "Colour of the inner face's tracks, bands and gear.", DefaultValueFactory = _ => defaults.FaceColor };
    var handColor = new Option<string>("--hand-color") { Description = "Colour of the hands (a bevel is shaded over it).", DefaultValueFactory = _ => defaults.HandColor };
    var glow = new Option<bool>("--glow") { Description = "Draw the light flare (use '--glow false' to leave it out).", DefaultValueFactory = _ => defaults.Glow };

    var command = new Command("clock", "Make an analogue clock: Roman numerals, a face in two layers (clock-quarter, IX to XII, and clock-rest) and three silver hands.")
    {
        output, width, height, time, backgroundColor, dialColor, faceColor, handColor, glow,
    };

    command.SetAction(async (parseResult, cancellationToken) =>
    {
        var target = parseResult.GetRequiredValue(output);
        var text = parseResult.GetRequiredValue(time);
        if (!TimeOnly.TryParse(text, CultureInfo.InvariantCulture, out var shown))
        {
            await Console.Error.WriteLineAsync($"Error: --time '{text}' isn't a time; use H:mm:ss, such as 7:29:04.");
            return 1;
        }

        try
        {
            var svg = new ClockGenerator().Create(new ClockOptions
            {
                Width = parseResult.GetValue(width),
                Height = parseResult.GetValue(height),
                Time = shown,
                BackgroundColor = parseResult.GetRequiredValue(backgroundColor),
                DialColor = parseResult.GetRequiredValue(dialColor),
                FaceColor = parseResult.GetRequiredValue(faceColor),
                HandColor = parseResult.GetRequiredValue(handColor),
                Glow = parseResult.GetValue(glow),
            });
            await File.WriteAllTextAsync(target.FullName, svg, cancellationToken);
            Console.WriteLine($"Wrote {target.FullName}");
            return 0;
        }
        catch (Exception ex) when (ex is ArgumentException or IOException)
        {
            await Console.Error.WriteLineAsync($"Error: {ex.Message}");
            return 1;
        }
    });

    return command;
}

static async Task<int> WriteSvgAsync(FileInfo input, FileInfo output, Func<Stream, Task<string>> create, CancellationToken cancellationToken)
{
    try
    {
        await using var stream = input.OpenRead();
        var svg = await create(stream);
        await File.WriteAllTextAsync(output.FullName, svg, cancellationToken);
        Console.WriteLine($"Wrote {output.FullName}");
        return 0;
    }
    catch (Exception ex) when (ex is InvalidDataException or ArgumentException or IOException)
    {
        await Console.Error.WriteLineAsync($"Error: {ex.Message}");
        return 1;
    }
}
