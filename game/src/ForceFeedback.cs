using SDL;
using static SDL.SDL3;

namespace RallyGame;

/// <summary>
/// Sends one constant force to a steering wheel through SDL3, since Godot itself only offers rumble.
/// Runs on its own thread so frame drops don't reach the player's hands. There is one for the whole program, and its thread
/// never changes: SDL ties the wheel to a hidden window of the thread that first opened it, and once that thread has
/// ended the wheel cannot be opened again. So it must outlive the scene, which is rebuilt for every drive.
/// </summary>
public sealed unsafe class ForceFeedback
{
    public static readonly ForceFeedback Shared = new();
    ForceFeedback() { }

    /// <summary>-1 to 1, positive pushes the wheel to the right.</summary>
    public volatile float Force;
    public volatile string Status = "Off";

    volatile bool _wanted, _quit;
    Thread? _thread;

    /// <param name="guid">Joystick GUID of the bound wheel, or null for none.</param>
    public void Use(string? guid)
    {
        _wanted = !string.IsNullOrEmpty(guid);
        if (!_wanted || _thread != null) return;
        _thread = new Thread(Loop) { IsBackground = true, Name = "ForceFeedback" };
        _thread.Start();
    }

    /// <summary>Lets go of the wheel for good. Only for when the program ends.</summary>
    public void Quit()
    {
        _quit = true;
        _thread?.Join(1000);
    }

    void Loop()
    {
        try
        {
            while (!_quit)
            {
                if (!_wanted) { Status = "Off"; Thread.Sleep(20); continue; }
                Drive();
                // Not there, or lost: the wheel may have been switched off, so try again every two seconds.
                for (int i = 0; i < 100 && _wanted && !_quit; i++) Thread.Sleep(20);
            }
        }
        catch (DllNotFoundException) { Status = "SDL3 library missing"; }
    }

    /// <summary>Opens the wheel and sends the force until it is no longer wanted or fails.</summary>
    void Drive()
    {
        SDL_Haptic* haptic = null;
        try
        {
            if (!SDL_InitSubSystem(SDL_InitFlags.SDL_INIT_HAPTIC)) { Status = $"Unavailable: {SDL_GetError()}"; return; }
            string? refused = null;
            using (var list = SDL_GetHaptics())
            {
                // A PC normally has one force feedback device, so take the first that supports constant force.
                for (int i = 0; list != null && i < list.Count && haptic == null; i++)
                {
                    var h = SDL_OpenHaptic(list[i]);
                    if (h == null) { refused = SDL_GetError(); continue; }
                    if ((SDL_GetHapticFeatures(h) & SDL_HAPTIC_CONSTANT) != 0) haptic = h; else SDL_CloseHaptic(h);
                }
            }
            if (haptic == null) { Status = refused != null ? $"The wheel cannot be opened: {refused}" : "No force feedback device found"; return; }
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
            long started = Environment.TickCount64;
            while (_wanted && !_quit)
            {
                // SDL counts where the force comes from: a positive level turns the wheel to the left. Measured on a T300RS.
                short level = (short)(Math.Clamp(Force, -1f, 1f) * -32000);
                if (level != last)
                {
                    effect.constant.level = last = level;
                    if (!SDL_UpdateHapticEffect(haptic, id, &effect)) { Status = $"Lost: {SDL_GetError()}"; return; }
                }
                // Wheels count the length of an effect in 16 bits of milliseconds. A T300RS stops even an endless one after 65
                // seconds, while its driver goes on reporting it as playing. Starting it again in time keeps the force alive.
                if (Environment.TickCount64 - started > 20_000)
                {
                    started = Environment.TickCount64;
                    if (!SDL_RunHapticEffect(haptic, id, 1)) { Status = $"Lost: {SDL_GetError()}"; return; }
                }
                Thread.Sleep(4);
            }
            SDL_StopHapticEffects(haptic);
        }
        finally { if (haptic != null) SDL_CloseHaptic(haptic); }
    }
}
