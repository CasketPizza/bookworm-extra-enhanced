using System;
using System.IO;
using Android.App;
using Android.Hardware;
using Android.Content;
using Android.Graphics;
using Android.OS;
using Android.Runtime;
using Android.Views;
using Android.Widget;
using Microsoft.Xna.Framework.Input;
using Sexy;

namespace Bookworm.Android
{
    // Declared in AndroidManifest.xml (not with [Activity]) under this Java name; the label is the app's
    // (ApplicationTitle).
    [Register("bookworm.android.GameActivity")]
    public class GameActivity : Microsoft.Xna.Framework.AndroidGameActivity, ISensorEventListener
    {
        private GameSurfaceLayout mSurfaceLayout;

        private SensorManager mSensorManager;

        private Sensor mAccelerometer;

        /// <summary>The first sample's sensor time (ns), so the game gets small times (it keeps them as floats).</summary>
        private long mSensorTimeBase = -1;

        /// <summary>Samples waiting past this many are dropped (the game is not updating).</summary>
        private const int MAX_PENDING_SAMPLES = 64;

        private const double STANDARD_GRAVITY = 9.80665;

        // The dark red of the curtain near the top edge of the game.
        private static readonly Color CurtainBarColor = Color.Rgb(93, 0, 0);

        protected override void OnCreate(Bundle bundle)
        {
            base.OnCreate(bundle);
            Window.AddFlags(WindowManagerFlags.KeepScreenOn);
            if (!OperatingSystem.IsAndroidVersionAtLeast(35))
            {
                // Older Android versions can paint the system bars themselves.
                Window.SetStatusBarColor(CurtainBarColor);
                Window.SetNavigationBarColor(CurtainBarColor);
            }
            // Let the game draw around the camera cutout too (the notch shows over it); by default the window
            // (and so the game's surface) stops short of it, leaving a black band.
            if (OperatingSystem.IsAndroidVersionAtLeast(30))
            {
                Window.Attributes.LayoutInDisplayCutoutMode = LayoutInDisplayCutoutMode.Always;
            }
            else if (OperatingSystem.IsAndroidVersionAtLeast(28))
            {
                Window.Attributes.LayoutInDisplayCutoutMode = LayoutInDisplayCutoutMode.ShortEdges;
            }
            Window.Attributes = Window.Attributes;
            Sexy.Main.AndroidFullscreen = GetSharedPreferences("bookworm", FileCreationMode.Private)
                .GetBoolean("fullscreen", true);
            Sexy.Main.AndroidFullscreenChanged = SetFullscreen;

            // The game data is read straight from the APK's assets; resolved paths are then the asset
            // paths ("Content/...").
            ContentFS.Root = ApkContentSource.AssetRoot;
            ContentFS.Source = new ApkContentSource(this);

            // Saves live in the app's data folder (Android/data/<package>/files), falling back to
            // internal storage if shared storage is unavailable.
            string saveDir = GetExternalFilesDir(null)?.AbsolutePath ?? FilesDir.AbsolutePath;
            Directory.CreateDirectory(saveDir);

            // Text fields open the system keyboard prompt, as iOS showed its keyboard.
            EditManager.TextPromptHandler = (theText, theDone) =>
                KeyboardInput.Show("Bookworm", "", theText).ContinueWith(t => theDone(t.IsCompletedSuccessfully ? t.Result : null));

            ImageFileLoader.PlatformDecoder = DecodeImage;
            // The layout follows the screen's shape (Constants.ChooseLayout), and again when it turns.
            Sexy.Main.NativeScreenSize = GetScreenSize();
            Sexy.Main.AppFactory = game => new BookWormApp(game);
            // Quitting closes the app for real (the game has already saved), so reopening it starts fresh.
            Sexy.Main.ExitHandler = () => RunOnUiThread(() =>
            {
                FinishAndRemoveTask();
                global::Android.OS.Process.KillProcess(global::Android.OS.Process.MyPid());
            });
            // Links (More Games) open in the browser or, for Google Play links, the Play Store app.
            Sexy.Main.OpenUrlHandler = theUrl => RunOnUiThread(() =>
            {
                try
                {
                    Intent intent = new Intent(Intent.ActionView, global::Android.Net.Uri.Parse(theUrl));
                    intent.AddFlags(ActivityFlags.NewTask);
                    StartActivity(intent);
                }
                catch (ActivityNotFoundException)
                {
                    Toast.MakeText(this, "No app can open " + theUrl, ToastLength.Long).Show();
                }
            });
            // Shaking the device scrambles, as on iOS: the accelerometer feeds BookWormApp's shake detector.
            mSensorManager = (SensorManager)GetSystemService(SensorService);
            mAccelerometer = mSensorManager?.GetDefaultSensor(SensorType.Accelerometer);
            // The kept texture set is read before the layout is chosen (Main's constructor).
            Sexy.Constants.StorageDir = saveDir;
            var game = new Sexy.Main();
            game.applicationStoragePath = saveDir;
            View view = (View)game.Services.GetService(typeof(View));
            game.AndroidSurfaceSize = () => new Microsoft.Xna.Framework.Point(view.Width, view.Height);
            mSurfaceLayout = new GameSurfaceLayout(this);
            mSurfaceLayout.AddView(view, new FrameLayout.LayoutParams(
                ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent));
            SetContentView(mSurfaceLayout);
            // Android 15+ can use the window background to tint the three-button navigation bar.
            Window.SetBackgroundDrawable(new global::Android.Graphics.Drawables.ColorDrawable(CurtainBarColor));
            if (OperatingSystem.IsAndroidVersionAtLeast(29))
            {
                // Apply after the window decor has loaded its theme. The dark red already provides contrast.
                Window.NavigationBarContrastEnforced = false;
            }
            ApplySystemBarMode();
            // The back button goes to the game instead of closing the activity.
            if (Build.VERSION.SdkInt >= BuildVersionCodes.Tiramisu)
            {
                OnBackInvokedDispatcher.RegisterOnBackInvokedCallback(0, new BackCallback());
            }
            game.Run();
        }

#pragma warning disable CA1422, CS0672
        public override void OnBackPressed()
        {
            Sexy.Main.BackRequested = true;
        }
#pragma warning restore CA1422, CS0672

        private class BackCallback : Java.Lang.Object, global::Android.Window.IOnBackInvokedCallback
        {
            public void OnBackInvoked()
            {
                Sexy.Main.BackRequested = true;
            }
        }

        /// <summary>
        /// Notes whether each navigation key comes from a TV remote (Sexy.Main.TvRemoteInput: only a remote can
        /// select Lex, the scramble button), and turns a remote's Menu button into a scramble.
        /// </summary>
        public override bool DispatchKeyEvent(KeyEvent e)
        {
            if (e.KeyCode == Keycode.Menu && IsTvRemote(e))
            {
                if (e.Action == KeyEventActions.Down && e.RepeatCount == 0)
                {
                    Sexy.Main.TvRemoteInput = true;
                    Sexy.Main.MenuRequested = true;
                }
                return true;
            }
            if (e.Action == KeyEventActions.Down && IsNavigationKey(e.KeyCode))
            {
                Sexy.Main.TvRemoteInput = IsTvRemote(e);
            }
            return base.DispatchKeyEvent(e);
        }

        private static bool IsNavigationKey(Keycode theKey)
        {
            switch (theKey)
            {
            case Keycode.DpadUp:
            case Keycode.DpadDown:
            case Keycode.DpadLeft:
            case Keycode.DpadRight:
            case Keycode.DpadCenter:
            case Keycode.Enter:
            case Keycode.NumpadEnter:
            case Keycode.ButtonA:
                return true;
            }
            return false;
        }

        /// <summary>
        /// A TV remote: a real device (not the on-screen keyboard) that is neither a controller (gamepad or
        /// joystick) nor a full keyboard.
        /// </summary>
        private static bool IsTvRemote(KeyEvent e)
        {
            InputDevice aDevice = e.Device;
            if (aDevice == null || aDevice.IsVirtual)
            {
                return false;
            }
            InputSourceType aSources = aDevice.Sources;
            if ((aSources & InputSourceType.Gamepad) == InputSourceType.Gamepad ||
                (aSources & InputSourceType.Joystick) == InputSourceType.Joystick)
            {
                return false;
            }
            return aDevice.KeyboardType != InputKeyboardType.Alphabetic;
        }

        protected override void OnResume()
        {
            base.OnResume();
            ApplySystemBarMode();
            if (mAccelerometer != null)
            {
                mSensorManager.RegisterListener(this, mAccelerometer, SensorDelay.Game);
            }
        }

        protected override void OnPause()
        {
            mSensorManager?.UnregisterListener(this);
            base.OnPause();
        }

        public void OnAccuracyChanged(Sensor sensor, [GeneratedEnum] SensorStatus accuracy)
        {
        }

        /// <summary>
        /// An accelerometer sample, in m/s² along the device's axes (x right, y up, z out of the screen; gravity
        /// reads +9.8 upwards). iOS gave g with gravity reading -1 downwards, hence the -1/9.8.
        /// </summary>
        public void OnSensorChanged(SensorEvent e)
        {
            if (e?.Sensor?.Type != SensorType.Accelerometer || e.Values == null || e.Values.Count < 3)
            {
                return;
            }
            if (mSensorTimeBase < 0)
            {
                mSensorTimeBase = e.Timestamp;
            }
            if (Sexy.Main.AccelerometerSamples.Count >= MAX_PENDING_SAMPLES)
            {
                return;
            }
            Sexy.Main.AccelerometerSamples.Enqueue(new double[]
            {
                (e.Timestamp - mSensorTimeBase) / 1e9,
                -e.Values[0] / STANDARD_GRAVITY,
                -e.Values[1] / STANDARD_GRAVITY,
                -e.Values[2] / STANDARD_GRAVITY
            });
        }

        public override void OnWindowFocusChanged(bool hasFocus)
        {
            base.OnWindowFocusChanged(hasFocus);
            if (hasFocus)
            {
                ApplySystemBarMode();
            }
        }

        /// <summary>
        /// Decodes an image file's bytes on the CPU with BitmapFactory (as MonoGame's Android FromStream
        /// does, but without uploading to the GPU and reading back). Pixels stay straight alpha, packed as
        /// SurfaceFormat.Color (ABGR in a uint).
        /// </summary>
        private static uint[] DecodeImage(byte[] theFileData, out int theWidth, out int theHeight)
        {
            theWidth = 0;
            theHeight = 0;
            BitmapFactory.Options options = new BitmapFactory.Options
            {
                InScaled = false,
                InDither = false,
                InPremultiplied = false,
                InPreferredConfig = Bitmap.Config.Argb8888
            };
            using (Bitmap bitmap = BitmapFactory.DecodeByteArray(theFileData, 0, theFileData.Length, options))
            {
                if (bitmap == null)
                {
                    return null;
                }
                theWidth = bitmap.Width;
                theHeight = bitmap.Height;
                int[] argb = new int[theWidth * theHeight];
                bitmap.GetPixels(argb, 0, theWidth, 0, 0, theWidth, theHeight);
                uint[] pixels = new uint[argb.Length];
                for (int i = 0; i < argb.Length; i++)
                {
                    uint p = (uint)argb[i];
                    // ARGB -> ABGR: swap red and blue.
                    pixels[i] = (p & 0xFF00FF00u) | ((p >> 16) & 0xFFu) | ((p & 0xFFu) << 16);
                }
                return pixels;
            }
        }

        /// <summary>
        /// Initial size for choosing the layout before Android measures the game surface.
        /// </summary>
        private Microsoft.Xna.Framework.Point GetScreenSize()
        {
            if (OperatingSystem.IsAndroidVersionAtLeast(30))
            {
                var currentMetrics = WindowManager.CurrentWindowMetrics;
                var bounds = currentMetrics.Bounds;
                if (Sexy.Main.AndroidFullscreen)
                {
                    return new Microsoft.Xna.Framework.Point(bounds.Width(), bounds.Height());
                }
                var insets = currentMetrics.WindowInsets.GetInsetsIgnoringVisibility(
                    WindowInsets.Type.SystemBars() | WindowInsets.Type.DisplayCutout());
                return new Microsoft.Xna.Framework.Point(
                    System.Math.Max(1, bounds.Width() - insets.Left - insets.Right),
                    System.Math.Max(1, bounds.Height() - insets.Top - insets.Bottom));
            }
            var metrics = new global::Android.Util.DisplayMetrics();
#pragma warning disable CA1422
            if (Sexy.Main.AndroidFullscreen)
            {
                WindowManager.DefaultDisplay.GetRealMetrics(metrics);
            }
            else
            {
                WindowManager.DefaultDisplay.GetMetrics(metrics);
            }
#pragma warning restore CA1422
            return new Microsoft.Xna.Framework.Point(metrics.WidthPixels, metrics.HeightPixels);
        }

        private void ApplySystemBarMode()
        {
            // MonoGame sets a legacy fullscreen flag on resume. The activity controls both bars.
            Window.ClearFlags(WindowManagerFlags.Fullscreen | WindowManagerFlags.ForceNotFullscreen);
            bool fullscreen = Sexy.Main.AndroidFullscreen;
            if (OperatingSystem.IsAndroidVersionAtLeast(30))
            {
#pragma warning disable CA1422 // API 35+ enforces edge-to-edge; older versions need it enabled here.
                Window.SetDecorFitsSystemWindows(false);
#pragma warning restore CA1422
                IWindowInsetsController controller = Window.InsetsController;
                if (controller != null)
                {
                    if (fullscreen)
                    {
                        controller.Hide(WindowInsets.Type.SystemBars());
                        controller.SystemBarsBehavior = (int)WindowInsetsControllerBehavior.ShowTransientBarsBySwipe;
                    }
                    else
                    {
                        // Keep the icons light over the curtain-colored inset areas.
                        controller.SetSystemBarsAppearance((int)WindowInsetsControllerAppearance.None,
                            (int)(WindowInsetsControllerAppearance.LightStatusBars |
                                WindowInsetsControllerAppearance.LightNavigationBars));
                        controller.Show(WindowInsets.Type.SystemBars());
                    }
                }
            }
            else
            {
#pragma warning disable CA1422
                Window.DecorView.SystemUiFlags = fullscreen
                    ? SystemUiFlags.LayoutStable | SystemUiFlags.LayoutHideNavigation |
                        SystemUiFlags.LayoutFullscreen | SystemUiFlags.HideNavigation | SystemUiFlags.Fullscreen |
                        SystemUiFlags.ImmersiveSticky
                    : SystemUiFlags.Visible;
#pragma warning restore CA1422
            }
            mSurfaceLayout.ApplyGameInsets(mSurfaceLayout.RootWindowInsets);
            mSurfaceLayout.RequestApplyInsets();
        }

        private void SetFullscreen(bool theFullscreen)
        {
            RunOnUiThread(() =>
            {
                Sexy.Main.AndroidFullscreen = theFullscreen;
                GetSharedPreferences("bookworm", FileCreationMode.Private).Edit()
                    .PutBoolean("fullscreen", theFullscreen).Apply();
                ApplySystemBarMode();
            });
        }

        private sealed class GameSurfaceLayout : FrameLayout
        {
            public GameSurfaceLayout(Context context) : base(context)
            {
            }

            public override WindowInsets OnApplyWindowInsets(WindowInsets insets)
            {
                ApplyGameInsets(insets);
                return base.OnApplyWindowInsets(insets);
            }

            public void ApplyGameInsets(WindowInsets insets)
            {
                bool fullscreen = Sexy.Main.AndroidFullscreen;
                if (OperatingSystem.IsAndroidVersionAtLeast(30))
                {
                    // Reserve the same space even while the bars animate or briefly change visibility.
                    var reserved = fullscreen ? global::Android.Graphics.Insets.None
                        : insets?.GetInsetsIgnoringVisibility(
                            WindowInsets.Type.SystemBars() | WindowInsets.Type.DisplayCutout());
                    if (reserved != null)
                    {
                        SetPadding(reserved.Left, reserved.Top, reserved.Right, reserved.Bottom);
                    }
                }

                // In fullscreen only, the Help title needs to avoid the notch inside the surface.
                Sexy.Main.SafeInsetTop = fullscreen && OperatingSystem.IsAndroidVersionAtLeast(28)
                    ? insets?.DisplayCutout?.SafeInsetTop ?? 0
                    : 0;
            }
        }
    }
}
