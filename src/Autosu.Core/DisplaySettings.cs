namespace Autosu.Core;

public sealed record DisplaySettings(bool? Fullscreen, double WindowWidth, double WindowHeight, double FullscreenWidth, double FullscreenHeight, bool? Letterboxing = null, double? LetterboxPositionX = null, double? LetterboxPositionY = null, int Schema = 0, long ReadAt = 0L);
