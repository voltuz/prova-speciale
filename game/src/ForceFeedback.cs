using Godot;
using SDL;
using static SDL.SDL3;

namespace RallyGame;

/// <summary>
/// Sends one constant force to a steering wheel through SDL3, since Godot itself only offers rumble.
/// Runs on its own thread so frame drops don't reach the player's hands.
/// </summary>
public sealed unsafe class ForceFeedback : IDisposable
{
    /// <summary>-1 to 1, positive pushes the wheel to the right.</summary>
    public volatile float Force;
    public volatile string Status = "Off";

    volatile bool _run;
    volatile string? _device;
    Thread? _thread;

    /// <param name="guid">Joystick GUID of the bound wheel, or null for none.</param>
    public void Use(string? guid)
    {
        if (guid == _device) return;
        Stop();
        _device = guid;
        if (string.IsNullOrEmpty(guid)) { Status = "Off"; return; }
        _run = true;
        _thread = new Thread(Loop) { IsBackground = true, Name = "ForceFeedback" };
        _thread.Start();
    }

    void Stop()
    {
        _run = false;
        _thread?.Join(1000);
        _thread = null;
    }

    public void Dispose() => Stop();

    void Loop()
    {
        SDL_Haptic* haptic = null;
        try
        {
            if (!SDL_InitSubSystem(SDL_InitFlags.SDL_INIT_HAPTIC)) { Status = $"Unavailable: {SDL_GetError()}"; return; }
            using (var list = SDL_GetHaptics())
            {
                // A PC normally has one force feedback device, so take the first that supports constant force.
                for (int i = 0; list != null && i < list.Count && haptic == null; i++)
                {
                    var h = SDL_OpenHaptic(list[i]);
                    if (h == null) continue;
                    if ((SDL_GetHapticFeatures(h) & SDL_HAPTIC_CONSTANT) != 0) haptic = h; else SDL_CloseHaptic(h);
                }
            }
            if (haptic == null) { Status = "No force feedback device found"; return; }
            SDL_SetHapticAutocenter(haptic, 0);
            SDL_SetHapticGain(haptic, 100);

            var effect = new SDL_HapticEffect();
            effect.constant.type = (SDL_HapticEffectType)SDL_HAPTIC_CONSTANT;
            effect.constant.direction.type = (SDL_HapticDirectionType)SDL_HAPTIC_STEERING_AXIS;
            effect.constant.length = SDL_HAPTIC_INFINITY;
            var id = SDL_CreateHapticEffect(haptic, &effect);
            if ((int)id < 0 || !SDL_RunHapticEffect(haptic, id, 1)) { Status = $"Effect refused: {SDL_GetError()}"; return; }
            Status = $"Active: {SDL_GetHapticName(haptic)}";
            short last = 0;
            while (_run)
            {
                short level = (short)(Math.Clamp(Force, -1f, 1f) * 32000);
                if (level != last)
                {
                    effect.constant.level = last = level;
                    if (!SDL_UpdateHapticEffect(haptic, id, &effect)) { Status = $"Lost: {SDL_GetError()}"; return; }
                }
                Thread.Sleep(4);
            }
            SDL_StopHapticEffects(haptic);
        }
        catch (DllNotFoundException) { Status = "SDL3 library missing"; }
        finally { if (haptic != null) SDL_CloseHaptic(haptic); }
    }
}
