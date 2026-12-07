// Kepler Drift native bridge (iOS). C# side: Game/Native.cs.
//   1) Haptic pattern [on ms, pause ms, on ms, ...]: each "on" duration picks a UIKit impact generator and an intensity:
//      >= 40 ms heavy, >= 22 medium, >= 12 light, below that a selection tick. Within a step the intensity grows with the
//      duration, so 24 ms and 38 ms (both medium) still feel different in the hand. Same thresholds as Birdie Smash, which
//      were tuned on device; Core Haptics was not needed for crisp single impacts.
//      The long signal pulse is the exception: a sustained buzz reads as "long" only with Core Haptics (a continuous event),
//      so KeplerHapticHold plays one CHHapticEventTypeHapticContinuous of the given length, falling back to three quick heavy
//      impacts on devices without Core Haptics support.
//   2) Reduce Motion: UIAccessibilityIsReduceMotionEnabled.
// Generators are allocated once and never released (works with ARC on or off); blocks capture only numbers.
#import <UIKit/UIKit.h>
#import <CoreHaptics/CoreHaptics.h>

static UIImpactFeedbackGenerator *kdHeavy = nil, *kdMedium = nil, *kdLight = nil;
static UISelectionFeedbackGenerator *kdSelect = nil;
// No API_AVAILABLE here: the deployment target is iOS 15 (CoreHaptics is 13+), and the attribute after an initializer
// does not compile (TestFlight run 47924601403, 2026-12-07).
static CHHapticEngine *kdEngine = nil;

static void kdWarm(void)
{
    // prepare keeps the Taptic Engine spun up for a few seconds; a cold first impact can arrive a frame late.
    [kdHeavy prepare]; [kdMedium prepare]; [kdLight prepare]; [kdSelect prepare];
}

static void kdSetup(void)
{
    if (kdHeavy != nil) return;
    kdHeavy = [[UIImpactFeedbackGenerator alloc] initWithStyle:UIImpactFeedbackStyleHeavy];
    kdMedium = [[UIImpactFeedbackGenerator alloc] initWithStyle:UIImpactFeedbackStyleMedium];
    kdLight = [[UIImpactFeedbackGenerator alloc] initWithStyle:UIImpactFeedbackStyleLight];
    kdSelect = [[UISelectionFeedbackGenerator alloc] init];
    kdWarm();
}

static void kdImpact(int ms)
{
    if (ms <= 0) return;
    kdSetup();
    UIImpactFeedbackGenerator *g = nil; double k = 1.0;
    if (ms >= 40) { g = kdHeavy; k = 0.7 + 0.3 * MIN(1.0, (ms - 40) / 30.0); }
    else if (ms >= 22) { g = kdMedium; k = 0.6 + 0.4 * MIN(1.0, (ms - 22) / 18.0); }
    else if (ms >= 12) { g = kdLight; k = 0.6 + 0.4 * MIN(1.0, (ms - 12) / 10.0); }
    if (g == nil) [kdSelect selectionChanged];
    else if (@available(iOS 13.0, *)) [g impactOccurredWithIntensity:k];
    else [g impactOccurred];
    kdWarm();
}

extern "C" void KeplerHaptic(const int *pattern, int n)
{
    if (pattern == NULL || n <= 0) return;
    if (n > 32) n = 32;
    double t = 0;
    for (int i = 0; i < n; i++)
    {
        int ms = pattern[i];
        if (i % 2 == 1) { if (ms > 0) t += ms / 1000.0; continue; }
        if (ms <= 0) continue;
        if (t <= 0) { kdImpact(ms); continue; }
        dispatch_after(dispatch_time(DISPATCH_TIME_NOW, (int64_t)(t * NSEC_PER_SEC)), dispatch_get_main_queue(), ^{ kdImpact(ms); });
    }
}

extern "C" void KeplerHapticHold(int ms, float intensity)
{
    if (ms <= 0) return;
    if (@available(iOS 13.0, *))
    {
        if ([CHHapticEngine capabilitiesForHardware].supportsHaptics)
        {
            NSError *err = nil;
            if (kdEngine == nil)
            {
                kdEngine = [[CHHapticEngine alloc] initAndReturnError:&err];
                kdEngine.playsHapticsOnly = YES;
                kdEngine.autoShutdownEnabled = YES;   // the engine sleeps between signals instead of draining the battery
            }
            if (kdEngine != nil && [kdEngine startAndReturnError:&err])
            {
                CHHapticEventParameter *i = [[CHHapticEventParameter alloc] initWithParameterID:CHHapticEventParameterIDHapticIntensity value:intensity];
                CHHapticEventParameter *s = [[CHHapticEventParameter alloc] initWithParameterID:CHHapticEventParameterIDHapticSharpness value:0.35f];
                CHHapticEvent *ev = [[CHHapticEvent alloc] initWithEventType:CHHapticEventTypeHapticContinuous parameters:@[i, s] relativeTime:0 duration:ms / 1000.0];
                CHHapticPattern *p = [[CHHapticPattern alloc] initWithEvents:@[ev] parameters:@[] error:&err];
                id<CHHapticPatternPlayer> player = p != nil ? [kdEngine createPlayerWithPattern:p error:&err] : nil;
                if (player != nil && [player startAtTime:CHHapticTimeImmediate error:&err]) return;
            }
        }
    }
    int fallback[] = { 45, 60, 45, 60, 45 };
    KeplerHaptic(fallback, 5);
}

extern "C" int KeplerReduceMotion(void)
{
    return UIAccessibilityIsReduceMotionEnabled() ? 1 : 0;
}
