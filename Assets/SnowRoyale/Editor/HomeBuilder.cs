using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SnowRoyale.EditorTools
{
    /// <summary>
    /// Builds the home page, the settings, the login and the page to arrange the buttons, and puts them into the scene.
    /// Safe to run again: it throws away its own old pages first. The Google number on LoginPage is kept.
    /// </summary>
    public static class HomeBuilder
    {
        const string Folder = "Assets/SnowRoyale/Home";
        static readonly Color Night = new Color(0.04f, 0.09f, 0.22f, 0.86f), Blue = new Color(0.13f, 0.27f, 0.5f), Orange = new Color(1f, 0.6f, 0.15f);
        static readonly Color Ice = new Color(0.45f, 0.7f, 1f, 0.55f), Pale = new Color(0.75f, 0.87f, 1f);
        static readonly Vector2 Middle = new Vector2(0.5f, 0.5f);

        static Sprite round, frame, snow, soft, gear, person;

        [MenuItem("SnowRoyale/Build Home Page")]
        public static void Build()
        {
            Pictures();
            var match = Object.FindAnyObjectByType<MatchManager>();
            var hud = Object.FindAnyObjectByType<Hud>();
            var safe = (RectTransform)hud.transform.Find("Safe Area");
            string google = string.Empty;
            var oldLogin = hud.GetComponentInChildren<LoginPage>(true);
            if (oldLogin != null) google = new SerializedObject(oldLogin).FindProperty("googleClientId").stringValue;
            foreach (string name in new[] { "Start Panel", "Home", "Settings", "Login", "Friends", "Arrange", "Settings Button", "Speed", "Pad Menu" })
                foreach (Transform parent in new[] { hud.transform, safe })
                    if (parent.Find(name) is Transform old && old != null) Object.DestroyImmediate(old.gameObject);

            // During a match.
            Text ping = hud.GetComponentInChildren<PingLabel>(true).GetComponent<Text>();
            Button small = Knob("Settings Button", safe, Vector2.one, new Vector2(-24f, -20f), 72f, gear);
            Text speed = Label("Speed", safe, Vector2.one, new Vector2(-116f, -72f), new Vector2(200f, 36f), 24, TextAnchor.UpperRight);
            speed.gameObject.AddComponent<FpsLabel>();
            // The messages in this corner make room for the button.
            foreach (Text text in new[] { ping, safe.Find("Feed").GetComponent<Text>() })
                if (text.rectTransform.anchorMin.x > 0.9f && text.rectTransform.anchoredPosition.x > -100f)
                    text.rectTransform.anchoredPosition += Vector2.left * 86f;

            TouchLayout layout = Arrange(hud.transform, safe);
            HomePage home = Home(hud.transform, match);
            SettingsPage settings = Settings(hud.transform, match, layout, small);
            LoginPage login = Login(hud.transform, google);
            Set(home, "settings", settings);
            Set(home, "login", login);
            Set(home, "friends", Friends(hud.transform, match));
            // Orders the pages from the bottom to the top.
            foreach (string name in new[] { "Home", "Arrange", "Settings", "Friends", "Login" }) hud.transform.Find(name).SetAsLastSibling();
            EndPage(hud, safe);
            Pad(hud, layout, home, settings, login);

            EditorSceneManager.MarkSceneDirty(match.gameObject.scene);
            EditorSceneManager.SaveScene(match.gameObject.scene);
            AssetDatabase.SaveAssets();
        }

        // ---------- The home page ----------

        static HomePage Home(Transform canvas, MatchManager match)
        {
            RectTransform root = Rect("Home", canvas, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var home = root.gameObject.AddComponent<HomePage>();
            RectTransform page = Rect("Page", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Panel(page, new Color(0.03f, 0.07f, 0.18f)).raycastTarget = true;

            // The painting always fills the screen. The light of the lanterns belongs to it, so it grows together with it.
            RectTransform painting = Rect("Painting", page, Middle, Middle, Vector2.zero, new Vector2(1600f, 900f));
            Panel(painting, Color.white).sprite = Picture("Porch");
            var fill = painting.gameObject.AddComponent<AspectRatioFitter>();
            fill.aspectRatio = 16f / 9f;
            fill.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            // Where the lanterns hang in the picture, and how big their light is.
            Vector3[] lights = { new(0.042f, 0.825f, 0.2f), new(0.26f, 0.63f, 0.13f), new(0.37f, 0.55f, 0.1f), new(0.146f, 0.445f, 0.12f), new(0.075f, 0.49f, 0.26f) };
            Image[] lanterns = lights.Select((l, i) =>
            {
                RectTransform glow = Rect("Glow", painting, new Vector2(l.x - l.z * 0.5f, l.y - l.z * 0.89f), new Vector2(l.x + l.z * 0.5f, l.y + l.z * 0.89f), Vector2.zero, Vector2.zero);
                Image image = Panel(glow, new Color(1f, 0.6f, 0.2f, 0.5f));
                image.sprite = soft;
                return image;
            }).ToArray();
            // The yeti in the chair sits on the porch, left of everything you can press, with snow falling in front.
            // It is as big as fits there, so on narrow screens it gets smaller.
            RectTransform safe = Rect("Porch Yeti", page, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            safe.gameObject.AddComponent<SafeArea>();
            RectTransform seat = Rect("Seat", safe, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            seat.offsetMin = new Vector2(24f, 44f);
            seat.offsetMax = new Vector2(-772f, -250f);
            RectTransform yeti = Rect("Yeti", seat, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            yeti.pivot = new Vector2(0.5f, 0f);
            Sprite chair = Picture("Yeti");
            var fit = yeti.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectRatio = chair.rect.width / chair.rect.height;
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            RectTransform shade = Rect("Shade", yeti, new Vector2(-0.06f, -0.05f), new Vector2(1.06f, 0.16f), Vector2.zero, Vector2.zero);
            Panel(shade, new Color(0.02f, 0.02f, 0.06f, 0.85f)).sprite = soft;
            RectTransform body = Rect("Picture", yeti, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Panel(body, new Color(0.95f, 0.95f, 1f)).sprite = chair;
            RectTransform[] flakes = Enumerable.Range(0, 26).Select(i =>
            {
                RectTransform flake = Rect("Flake", page, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.one * (6f + i * 7 % 11));
                Panel(flake, new Color(1f, 1f, 1f, 0.35f + i % 4 * 0.12f)).sprite = soft;
                return flake;
            }).ToArray();

            RectTransform content = Rect("Content", page, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            content.gameObject.AddComponent<SafeArea>();
            Text title = Label("Title", content, Vector2.one, new Vector2(-50f, -74f), new Vector2(700f, 150f), 126, TextAnchor.MiddleCenter);
            title.text = "ICE COLD";
            foreach (Outline line in title.GetComponents<Outline>()) line.effectDistance = new Vector2(5f, -5f);
            var drop = title.gameObject.AddComponent<Shadow>();
            drop.effectColor = new Color(0.1f, 0.45f, 1f, 0.9f);
            drop.effectDistance = new Vector2(0f, -10f);
            Label("Goal", content, Vector2.one, new Vector2(-50f, -216f), new Vector2(700f, 40f), 27, TextAnchor.MiddleCenter).text = "Grab a gun, beat the storm, be the last one standing";

            Button account = Plate("Account", content, Vector2.up, new Vector2(24f, -20f), new Vector2(330f, 72f), string.Empty, 26, Night, out Text who);
            Icon(account.transform, person, new Vector2(0f, 0.5f), new Vector2(40f, 0f), 46f);
            who.alignment = TextAnchor.MiddleLeft;
            who.rectTransform.anchoredPosition = new Vector2(36f, 0f);
            who.rectTransform.sizeDelta = new Vector2(236f, 72f);
            who.resizeTextForBestFit = true;
            who.resizeTextMaxSize = 26;
            who.resizeTextMinSize = 14;
            Button options = Knob("Settings", content, Vector2.one, new Vector2(-24f, -20f), 72f, gear);

            string[] names = { "ONLINE BATTLE", "SOLO BATTLE", "QUICK FIGHT", "PRACTICE" };
            string[] words = { "Real players and bots,\n40 fighters", "You against 39 bots,\nno internet needed", "12 fighters, small circle,\nabout 2 minutes", "No storm, and the bots\ndo not shoot back" };
            var frames = new Image[names.Length];
            Button[] modes = names.Select((name, i) =>
            {
                Button card = Plate(name, content, new Vector2(1f, 0f), new Vector2(i % 2 == 0 ? -410f : -50f, i < 2 ? 372f : 214f), new Vector2(340f, 142f), string.Empty, 26, Night, out Text text);
                Object.DestroyImmediate(text.gameObject);
                Label("Name", card.transform, new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(320f, 40f), 30, TextAnchor.UpperCenter).text = name;
                Text more = Label("About", card.transform, new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(320f, 64f), 22, TextAnchor.LowerCenter);
                more.text = words[i];
                more.color = Pale;
                RectTransform rim = Rect("Frame", card.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                frames[i] = Panel(rim, Ice);
                frames[i].sprite = frame;
                frames[i].type = Image.Type.Sliced;
                return card;
            }).ToArray();

            Button play = Plate("Play", content, new Vector2(1f, 0f), new Vector2(-50f, 70f), new Vector2(430f, 122f), "PLAY", 62, Orange, out Text playText);
            Button friends = Plate("Friends", content, new Vector2(1f, 0f), new Vector2(-500f, 70f), new Vector2(250f, 122f), "PLAY WITH\nFRIENDS", 30, Blue, out _);
            Snow(friends.transform);
            Snow(play.transform);
            Text status = Label("Status", content, new Vector2(1f, 0f), new Vector2(-50f, 524f), new Vector2(700f, 80f), 28, TextAnchor.LowerCenter);

            Set(home, "match", match);
            Set(home, "page", page.gameObject);
            Set(home, "modes", modes);
            Set(home, "modeFrames", frames);
            Set(home, "playButton", play);
            Set(home, "playText", playText);
            Set(home, "friendsButton", friends);
            Set(home, "status", status);
            Set(home, "settingsButton", options);
            Set(home, "accountButton", account);
            Set(home, "accountText", who);
            Set(home, "lanterns", lanterns);
            Set(home, "flakes", flakes);
            return home;
        }

        // ---------- The settings ----------

        static SettingsPage Settings(Transform canvas, MatchManager match, TouchLayout layout, Button small)
        {
            RectTransform box = Window("Settings", canvas, new Vector2(1100f, 760f), "SETTINGS", out GameObject page, out Button close, out RectTransform root);
            var settings = root.gameObject.AddComponent<SettingsPage>();
            string[] names = { "GRAPHICS", "CONTROLS", "SOUND" };
            Button[] tabs = names.Select((name, i) => Plate(name, box, new Vector2(0.5f, 1f), new Vector2(-330f + 330f * i, -120f), new Vector2(310f, 74f), name, 30, Blue, out _)).ToArray();
            RectTransform[] sheets = names.Select(name => Rect(name + " Sheet", box, Vector2.zero, Vector2.one, new Vector2(0f, -40f), new Vector2(-80f, -320f))).ToArray();

            Transform look = sheets[0];
            Choice(look, 0, "Picture", Setting.Quality, ("AUTO", 0f), ("LOW", 1f), ("MEDIUM", 2f), ("HIGH", 3f));
            RectTransform speed = Choice(look, 1, "Speed (fps)", Setting.Speed, ("AUTO", 0f), ("30", 30f), ("60", 60f), ("120", 120f));
            Choice(look, 2, "Screen shake", Setting.Shake, ("OFF", 0f), ("ON", 1f));
            Choice(look, 3, "Show speed", Setting.ShowSpeed, ("OFF", 0f), ("ON", 1f));
            Hint(look, "AUTO makes the picture simpler when your device gets slow.");

            Transform controls = sheets[1];
            Choice(controls, 0, "Lock on enemies", Setting.AutoLock, ("OFF", 0f), ("ON", 1f));
            Choice(controls, 1, "Left-handed", Setting.LeftHanded, ("OFF", 0f), ("ON", 1f));
            Amount(controls, 2, "Opacity", Setting.Solid, TouchLayout.Clear, 1f);
            Button adjust = Plate("Adjust", controls, new Vector2(0.5f, 0f), new Vector2(0f, -76f), new Vector2(520f, 70f), "MOVE AND RESIZE", 28, Orange, out _);
            Label("Keys", controls, new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(1000f, 60f), 20, TextAnchor.MiddleCenter).text =
                "Keyboard: WASD move, mouse aims and shoots, Space jumps, Q rolls,\nE takes a gun, R reloads, M map, N sound, V voice, Esc settings";

            Transform sound = sheets[2];
            Amount(sound, 0, "All sounds", Setting.Volume, 0f, 1f);
            Amount(sound, 1, "Music", Setting.Music, 0f, 1f);
            Amount(sound, 2, "Wind and storm", Setting.Wind, 0f, 1f);
            Amount(sound, 3, "Voices of friends", Setting.Voices, 0f, 1f);
            Choice(sound, 4, "Show steps and fights", Setting.SoundMarks, ("OFF", 0f), ("ON", 1f));
            Hint(sound, "Marks round your yeti point at steps and fights you cannot see.\nUse headphones to hear where they are.", -56f);

            Button leave = Plate("Leave", box, Vector2.zero, new Vector2(30f, 24f), new Vector2(270f, 66f), "LEAVE MATCH", 26, new Color(0.8f, 0.22f, 0.25f), out _);
            // Not on top of the keys.
            ((RectTransform)leave.transform).anchoredPosition = new Vector2(36f, 692f - 14f);

            Set(settings, "match", match);
            Set(settings, "layout", layout);
            Set(settings, "page", page);
            Set(settings, "tabs", tabs);
            Set(settings, "sheets", sheets.Select(s => s.gameObject).ToArray());
            Set(settings, "closeButton", close);
            Set(settings, "leaveButton", leave);
            Set(settings, "adjustButton", adjust);
            Set(settings, "matchButton", small);
            Set(settings, "speedRow", speed.gameObject);
            page.SetActive(false);
            return settings;
        }

        static RectTransform Row(Transform sheet, int number, string name)
        {
            RectTransform row = Rect(name, sheet, Vector2.up, Vector2.one, new Vector2(0f, -40f - 82f * number), new Vector2(0f, 72f));
            row.pivot = new Vector2(0.5f, 0.5f);
            Label("Name", row, new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(360f, 50f), 30, TextAnchor.MiddleLeft).text = name;
            return row;
        }

        static RectTransform Choice(Transform sheet, int number, string name, Setting setting, params (string text, float value)[] options)
        {
            RectTransform row = Row(sheet, number, name);
            const float wide = 150f, gap = 10f;
            Button[] buttons = options.Select((o, i) => Plate(o.text, row, new Vector2(1f, 0.5f), new Vector2(-10f - (options.Length - 1 - i) * (wide + gap), 0f), new Vector2(wide, 62f), o.text, 25, Blue, out _)).ToArray();
            var logic = row.gameObject.AddComponent<ChoiceRow>();
            var so = new SerializedObject(logic);
            so.FindProperty("setting").enumValueIndex = (int)setting;
            SerializedProperty values = so.FindProperty("values");
            values.arraySize = options.Length;
            for (int i = 0; i < options.Length; i++) values.GetArrayElementAtIndex(i).floatValue = options[i].value;
            so.ApplyModifiedPropertiesWithoutUndo();
            Set(logic, "options", buttons);
            return row;
        }

        static void Amount(Transform sheet, int number, string name, Setting setting, float least, float most)
        {
            RectTransform row = Row(sheet, number, name);
            Slider slider = Bar(row, least, most, 490f, out Text percent);
            var logic = row.gameObject.AddComponent<SliderRow>();
            Set(logic, "slider", slider);
            Set(logic, "number", percent);
            var so = new SerializedObject(logic);
            so.FindProperty("setting").enumValueIndex = (int)setting;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static Slider Bar(RectTransform row, float least, float most, float wide, out Text percent)
        {
            RectTransform area = Rect("Slider", row, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-130f, 0f), new Vector2(wide, 60f));
            Panel(area, Color.clear).raycastTarget = true;
            RectTransform track = Rect("Track", area, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(0f, 20f));
            track.pivot = Middle;
            Sliced(track, Blue);
            RectTransform fillArea = Rect("Fill Area", area, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(-20f, 20f));
            fillArea.pivot = Middle;
            RectTransform fill = Rect("Fill", fillArea, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(20f, 0f));
            Sliced(fill, Orange);
            RectTransform slide = Rect("Slide", area, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-52f, 0f));
            RectTransform knob = Rect("Knob", slide, Vector2.zero, Vector2.up, Vector2.zero, new Vector2(52f, -8f));
            knob.pivot = Middle;
            Image look = Panel(knob, Color.white);
            look.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            look.raycastTarget = true;
            var slider = area.gameObject.AddComponent<Slider>();
            slider.fillRect = fill;
            slider.handleRect = knob;
            slider.targetGraphic = look;
            slider.minValue = least;
            slider.maxValue = most;
            slider.navigation = new Navigation { mode = Navigation.Mode.None };
            percent = Label("Number", row, new Vector2(1f, 0.5f), new Vector2(-10f, 0f), new Vector2(110f, 50f), 28, TextAnchor.MiddleRight);
            return slider;
        }

        static void Hint(Transform sheet, string text, float y = 0f)
        {
            Text hint = Label("Hint", sheet, new Vector2(0.5f, 0f), new Vector2(0f, y), new Vector2(1000f, 40f), 24, TextAnchor.MiddleCenter);
            hint.text = text;
            hint.color = Pale;
        }

        // ---------- The login ----------

        static LoginPage Login(Transform canvas, string google)
        {
            RectTransform box = Window("Login", canvas, new Vector2(860f, 800f), "WHO IS PLAYING?", out GameObject page, out Button close, out RectTransform root);
            var login = root.gameObject.AddComponent<LoginPage>();
            RectTransform outside = Rect("Outside", box, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            RectTransform inside = Rect("Inside", box, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            Button guest = Plate("Guest", outside, new Vector2(0.5f, 1f), new Vector2(0f, -130f), new Vector2(700f, 96f), "PLAY AS GUEST", 38, Orange, out _);
            Text or = Label("Or", outside, new Vector2(0.5f, 1f), new Vector2(0f, -246f), new Vector2(700f, 40f), 25, TextAnchor.MiddleCenter);
            or.text = "or use an account, the same on every device";
            or.color = Pale;
            InputField email = Field("Email", outside, -300f, "Email", InputField.ContentType.EmailAddress);
            InputField password = Field("Password", outside, -390f, "Password", InputField.ContentType.Password);
            Button enter = Plate("Log In", outside, new Vector2(0.5f, 1f), new Vector2(-178f, -484f), new Vector2(344f, 80f), "LOG IN", 30, Blue, out _);
            Button create = Plate("Create", outside, new Vector2(0.5f, 1f), new Vector2(178f, -484f), new Vector2(344f, 80f), "NEW ACCOUNT", 30, Blue, out _);
            Button google1 = Plate("Google", outside, new Vector2(0.5f, 1f), new Vector2(0f, -578f), new Vector2(700f, 74f), "LOG IN WITH GOOGLE", 28, new Color(0.26f, 0.52f, 0.96f), out _);
            Text tip = Label("Tip", outside, new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(780f, 56f), 20, TextAnchor.LowerCenter);
            tip.text = "Make a new password only for this game, and write it down.\nA forgotten password cannot be sent to you yet.";
            tip.color = Pale;
            Text message = Label("Message", outside, new Vector2(0.5f, 0f), new Vector2(0f, 84f), new Vector2(780f, 60f), 23, TextAnchor.MiddleCenter);
            message.color = new Color(1f, 0.82f, 0.4f);
            message.horizontalOverflow = HorizontalWrapMode.Wrap;

            Text who = Label("Who", inside, Middle, new Vector2(0f, 70f), new Vector2(780f, 120f), 36, TextAnchor.MiddleCenter);
            Button leave = Plate("Log Out", inside, Middle, new Vector2(0f, -80f), new Vector2(400f, 86f), "LOG OUT", 32, Blue, out _);

            Set(login, "page", page);
            Set(login, "outside", outside.gameObject);
            Set(login, "inside", inside.gameObject);
            Set(login, "email", email);
            Set(login, "password", password);
            Set(login, "message", message);
            Set(login, "who", who);
            Set(login, "loginButton", enter);
            Set(login, "createButton", create);
            Set(login, "googleButton", google1);
            Set(login, "guestButton", guest);
            Set(login, "logoutButton", leave);
            Set(login, "closeButton", close);
            var so = new SerializedObject(login);
            so.FindProperty("googleClientId").stringValue = google;
            so.ApplyModifiedPropertiesWithoutUndo();
            page.SetActive(false);
            return login;
        }

        // ---------- A lobby for friends ----------

        static FriendsPage Friends(Transform canvas, MatchManager match)
        {
            RectTransform box = Window("Friends", canvas, new Vector2(860f, 640f), "PLAY WITH FRIENDS", out GameObject page, out Button close, out RectTransform root);
            var friends = root.gameObject.AddComponent<FriendsPage>();
            RectTransform outside = Rect("Outside", box, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            RectTransform inside = Rect("Inside", box, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var top = new Vector2(0.5f, 1f);

            Button host = Plate("Host", outside, top, new Vector2(0f, -140f), new Vector2(700f, 100f), "HOST A LOBBY", 40, Orange, out _);
            Text or = Label("Or", outside, top, new Vector2(0f, -276f), new Vector2(700f, 40f), 25, TextAnchor.MiddleCenter);
            or.text = "or type the code you got from a friend";
            or.color = Pale;
            InputField code = Field("Code", outside, -330f, "Code", InputField.ContentType.Standard);
            code.characterLimit = 10;
            var line = (RectTransform)code.transform;
            line.sizeDelta = new Vector2(440f, 84f);
            line.anchoredPosition = new Vector2(-130f, -330f);
            Button join = Plate("Join", outside, top, new Vector2(230f, -330f), new Vector2(240f, 84f), "JOIN", 34, Blue, out _);
            Text message = Label("Message", outside, new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(780f, 110f), 26, TextAnchor.MiddleCenter);
            message.color = new Color(1f, 0.82f, 0.4f);

            Text number = Label("Lobby Code", inside, top, new Vector2(0f, -140f), new Vector2(780f, 130f), 108, TextAnchor.MiddleCenter);
            number.color = new Color(1f, 0.82f, 0.4f);
            Text people = Label("People", inside, top, new Vector2(0f, -290f), new Vector2(780f, 90f), 30, TextAnchor.MiddleCenter);
            Button start = Plate("Start", inside, new Vector2(0.5f, 0f), new Vector2(160f, 60f), new Vector2(380f, 110f), "START", 46, Orange, out _);
            Button bots = Plate("Bots", inside, new Vector2(0.5f, 0f), new Vector2(-200f, 60f), new Vector2(300f, 110f), "BOTS: YES", 30, Blue, out Text botsText);

            Set(friends, "match", match);
            Set(friends, "page", page);
            Set(friends, "outside", outside.gameObject);
            Set(friends, "inside", inside.gameObject);
            Set(friends, "hostButton", host);
            Set(friends, "code", code);
            Set(friends, "joinButton", join);
            Set(friends, "message", message);
            Set(friends, "codeText", number);
            Set(friends, "peopleText", people);
            Set(friends, "startButton", start);
            Set(friends, "botsButton", bots);
            Set(friends, "botsText", botsText);
            Set(friends, "closeButton", close);
            VoiceBuilder.LobbyButton(inside, Plate("Voice", inside, top, new Vector2(0f, -384f), new Vector2(460f, 74f), "VOICE IS OFF", 28, Night, out Text voiceText), voiceText);
            page.SetActive(false);
            inside.gameObject.SetActive(false);
            return friends;
        }

        static InputField Field(string name, Transform parent, float y, string hint, InputField.ContentType type)
        {
            RectTransform rect = Rect(name, parent, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(700f, 76f));
            Image back = Sliced(rect, new Color(0.9f, 0.95f, 1f));
            back.raycastTarget = true;
            Text Line(string part, Color colour)
            {
                Text text = Label(part, rect, Vector2.zero, Vector2.zero, Vector2.zero, 30, TextAnchor.MiddleLeft);
                RectTransform r = text.rectTransform;
                r.anchorMax = Vector2.one;
                r.pivot = Middle;
                r.offsetMin = new Vector2(24f, 6f);
                r.offsetMax = new Vector2(-24f, -6f);
                Object.DestroyImmediate(text.GetComponent<Outline>());
                text.color = colour;
                text.supportRichText = false;
                text.horizontalOverflow = HorizontalWrapMode.Wrap;
                return text;
            }
            Text ghost = Line("Hint", new Color(0.35f, 0.45f, 0.6f)), typed = Line("Text", new Color(0.05f, 0.1f, 0.25f));
            ghost.text = hint;
            var field = rect.gameObject.AddComponent<InputField>();
            field.textComponent = typed;
            field.placeholder = ghost;
            field.contentType = type;
            field.characterLimit = type == InputField.ContentType.Password ? 30 : 100;
            field.targetGraphic = back;
            return field;
        }

        // ---------- Arranging the buttons ----------

        static TouchLayout Arrange(Transform canvas, Transform safe)
        {
            RectTransform root = Rect("Arrange", canvas, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            RectTransform page = Rect("Page", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Panel(page, new Color(0.3f, 0.45f, 0.65f)).raycastTarget = true;
            RectTransform content = Rect("Content", page, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            content.gameObject.AddComponent<SafeArea>();
            RectTransform tools = Rect("Tools", content, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var above = tools.gameObject.AddComponent<Canvas>();
            tools.gameObject.AddComponent<GraphicRaycaster>();
            Label("Title", tools, new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(1200f, 50f), 32, TextAnchor.MiddleCenter).text = "Drag to move. Tap a piece to change its size.";
            Button done = Plate("Done", tools, new Vector2(0.5f, 1f), new Vector2(130f, -86f), new Vector2(230f, 74f), "DONE", 32, Orange, out _);
            Button reset = Plate("Reset", tools, new Vector2(0.5f, 1f), new Vector2(-130f, -86f), new Vector2(230f, 74f), "RESET", 32, Blue, out _);
            RectTransform board = Rect("Board", tools, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -216f), new Vector2(680f, 180f));
            Sliced(board, Night);
            RectTransform sizeRow = Row(board, 0, "Size"), solidRow = Row(board, 1, "Solid");
            var sizeName = sizeRow.Find("Name").GetComponent<Text>();
            Slider size = Bar(sizeRow, TouchLayout.Small, TouchLayout.Big, 290f, out Text sizeNumber);
            foreach (RectTransform row in new[] { sizeRow, solidRow })
            {
                row.anchoredPosition += new Vector2(0f, -7f);
                row.sizeDelta = new Vector2(-24f, 72f);
                var words = row.Find("Name").GetComponent<Text>();
                words.rectTransform.sizeDelta = new Vector2(230f, 50f);
                words.fontSize = 26;
            }
            solidRow.Find("Name").GetComponent<Text>().text = "OPACITY";
            Slider solid = Bar(solidRow, TouchLayout.Clear, 1f, 290f, out Text solidNumber);
            var solidLogic = solidRow.gameObject.AddComponent<SliderRow>();
            Set(solidLogic, "slider", solid);
            Set(solidLogic, "number", solidNumber);
            var solidSetting = new SerializedObject(solidLogic);
            solidSetting.FindProperty("setting").enumValueIndex = (int)Setting.Solid;
            solidSetting.ApplyModifiedPropertiesWithoutUndo();

            Transform touch = safe.Find("Touch Controls");
            Canvas layer = touch.GetComponent<Canvas>();
            if (layer == null) layer = touch.gameObject.AddComponent<Canvas>();
            if (touch.GetComponent<GraphicRaycaster>() == null) touch.gameObject.AddComponent<GraphicRaycaster>();

            var layout = root.gameObject.AddComponent<TouchLayout>();
            Set(layout, "touchRoot", touch.gameObject);
            Set(layout, "tools", above);
            Set(layout, "sizeSlider", size);
            Set(layout, "sizeName", sizeName);
            Set(layout, "sizeNumber", sizeNumber);
            Set(layout, "layer", layer);
            Set(layout, "editor", page.gameObject);
            Set(layout, "doneButton", done);
            Set(layout, "resetButton", reset);
            var so = new SerializedObject(layout);
            SerializedProperty pieces = so.FindProperty("pieces");
            string[] names = { "Move Stick", "Aim Stick", "Shoot", "Roll", "Jump", "Reload", "Take", "Mini Map", "Voice" };
            string[] titles = { "MOVE STICK", "AIM STICK", "SHOOT", "ROLL", "JUMP", "RELOAD", "TAKE A GUN", "SMALL MAP", "VOICE" };
            Transform[] others = { safe.Find("Swap"), safe.Find("Mini Map/Small"), safe.Find("Voice") };
            var looks = new List<CanvasGroup> { Look(touch) };
            pieces.arraySize = names.Length;
            for (int i = 0; i < names.Length; i++)
            {
                Transform piece = i < 6 ? touch.Find(names[i]) : others[i - 6];
                RectTransform copy = null;
                if (i >= 6)
                {
                    // These are not always on the screen, so a copy without any logic stands there while arranging.
                    Centre((RectTransform)piece);
                    copy = (RectTransform)Object.Instantiate(piece, content);
                    copy.name = names[i];
                    foreach (MonoBehaviour part in copy.GetComponentsInChildren<MonoBehaviour>(true).Where(m => m is VoiceButton or Button or MapMarks).ToArray()) Object.DestroyImmediate(part);
                    foreach (Graphic part in copy.GetComponentsInChildren<Graphic>(true)) part.raycastTarget = false;
                    foreach (Transform part in copy.GetComponentsInChildren<Transform>(true)) part.gameObject.SetActive(true);
                    if (copy.GetComponentInChildren<RawImage>() is RawImage photo && photo != null) photo.uvRect = new Rect(0.36f, 0.36f, 0.28f, 0.28f);
                    if (names[i] == "Voice") copy.Find("Button").GetComponent<Image>().color = new Color(0.16f, 0.2f, 0.3f, 0.85f);
                    looks.Add(Look(piece));
                    looks.Add(Look(copy));
                }
                else if (i < 2)
                {
                    VirtualStick stick = piece.GetComponent<VirtualStick>();
                    Set(stick, "look", Look(piece.Find("Ring")));
                    var hidden = new SerializedObject(stick);
                    hidden.FindProperty("appearsOnTouch").boolValue = i == 1;
                    hidden.ApplyModifiedPropertiesWithoutUndo();
                }
                SerializedProperty p = pieces.GetArrayElementAtIndex(i);
                p.FindPropertyRelative("name").stringValue = names[i];
                p.FindPropertyRelative("rect").objectReferenceValue = i < 2 ? piece.Find("Ring") : piece;
                p.FindPropertyRelative("title").stringValue = titles[i];
                p.FindPropertyRelative("stick").objectReferenceValue = piece.GetComponent<VirtualStick>();
                p.FindPropertyRelative("copy").objectReferenceValue = copy;
                p.FindPropertyRelative("stays").boolValue = i > 6;
            }
            SerializedProperty groups = so.FindProperty("looks");
            groups.arraySize = looks.Count;
            for (int i = 0; i < looks.Count; i++) groups.GetArrayElementAtIndex(i).objectReferenceValue = looks[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            page.gameObject.SetActive(false);
            return layout;
        }

        static CanvasGroup Look(Transform of)
        {
            var look = of.GetComponent<CanvasGroup>();
            return look != null ? look : of.gameObject.AddComponent<CanvasGroup>();
        }

        /// <summary>Lets it grow and move from its middle, without changing where it is.</summary>
        static void Centre(RectTransform rect)
        {
            rect.anchoredPosition += (Middle - rect.pivot) * rect.sizeDelta;
            rect.pivot = Middle;
        }

        static void EndPage(Hud hud, Transform safe)
        {
            Transform end = safe.Find("End Panel");
            if (end.Find("Home") is Transform old && old != null) Object.DestroyImmediate(old.gameObject);
            Button home = Plate("Home", end, Middle, new Vector2(0f, -190f), new Vector2(400f, 84f), "HOME", 34, Blue, out _);
            Set(hud, "homeButton", home);
            // Play Again gets the same look as the other buttons.
            var again = (Button)new SerializedObject(hud).FindProperty("againButton").objectReferenceValue;
            var plate = (Image)again.targetGraphic;
            plate.sprite = round;
            plate.type = Image.Type.Sliced;
            plate.color = Orange;
        }

        /// <summary>The ring that a game controller moves over all pages.</summary>
        static void Pad(Hud hud, TouchLayout layout, HomePage home, SettingsPage settings, LoginPage login)
        {
            RectTransform root = Rect("Pad Menu", hud.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var above = root.gameObject.AddComponent<Canvas>();
            above.overrideSorting = true;
            above.sortingOrder = 70;
            RectTransform ring = Rect("Ring", root, Middle, Middle, Vector2.zero, Vector2.one * 100f);
            Image line = Panel(ring, Color.white);
            line.sprite = frame;
            line.type = Image.Type.Sliced;
            line.raycastTarget = false;
            // Thicker than every frame on the pages, with a dark rim, so that it is seen on any colour.
            line.pixelsPerUnitMultiplier = 0.55f;
            foreach (float far in new[] { 3f, -3f })
            {
                var rim = ring.gameObject.AddComponent<Outline>();
                rim.effectColor = new Color(0.02f, 0.05f, 0.15f, 0.9f);
                rim.effectDistance = new Vector2(far, far);
            }
            ring.gameObject.SetActive(false);

            var menu = root.gameObject.AddComponent<PadMenu>();
            Set(menu, "ring", ring);
            Object Part(Object of, string field) => new SerializedObject(of).FindProperty(field).objectReferenceValue;
            Object FirstOf(Object of, string field) => new SerializedObject(of).FindProperty(field).GetArrayElementAtIndex(0).objectReferenceValue;
            var friends = hud.GetComponentInChildren<FriendsPage>(true);
            (Object page, Object first, Object back)[] all =
            {
                (Part(layout, "editor"), Part(layout, "doneButton"), Part(layout, "doneButton")),
                (Part(settings, "page"), FirstOf(settings, "tabs"), Part(settings, "closeButton")),
                (Part(login, "page"), Part(login, "guestButton"), Part(login, "closeButton")),
                (Part(friends, "page"), Part(friends, "hostButton"), Part(friends, "closeButton")),
                (Part(hud, "endPanel"), Part(hud, "againButton"), null),
                (Part(home, "page"), Part(home, "playButton"), null),
            };
            var so = new SerializedObject(menu);
            SerializedProperty pages = so.FindProperty("pages");
            pages.arraySize = all.Length;
            for (int i = 0; i < all.Length; i++)
            {
                SerializedProperty p = pages.GetArrayElementAtIndex(i);
                p.FindPropertyRelative("shown").objectReferenceValue = all[i].page;
                p.FindPropertyRelative("first").objectReferenceValue = all[i].first;
                p.FindPropertyRelative("back").objectReferenceValue = all[i].back;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------- Pieces ----------

        static RectTransform Window(string name, Transform canvas, Vector2 size, string title, out GameObject page, out Button close, out RectTransform root)
        {
            root = Rect(name, canvas, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            RectTransform sheet = Rect("Page", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            page = sheet.gameObject;
            Panel(sheet, new Color(0.02f, 0.05f, 0.14f, 0.7f)).raycastTarget = true;
            RectTransform box = Rect("Box", sheet, Middle, Middle, Vector2.zero, size);
            Sliced(box, new Color(0.06f, 0.13f, 0.3f));
            RectTransform rim = Rect("Frame", box, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Image line = Panel(rim, Ice);
            line.sprite = frame;
            line.type = Image.Type.Sliced;
            Snow(box);
            Label("Title", box, new Vector2(0.5f, 1f), new Vector2(0f, -36f), new Vector2(700f, 60f), 46, TextAnchor.MiddleCenter).text = title;
            close = Plate("Close", box, Vector2.one, new Vector2(-24f, -30f), new Vector2(76f, 70f), "X", 36, Orange, out _);
            return box;
        }

        static Button Plate(string name, Transform parent, Vector2 anchor, Vector2 at, Vector2 size, string label, int letters, Color colour, out Text text)
        {
            RectTransform rect = Rect(name, parent, anchor, anchor, at, size);
            Image image = Sliced(rect, colour);
            image.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            text = Label("Label", rect, Middle, Vector2.zero, size, letters, TextAnchor.MiddleCenter);
            text.text = label;
            return button;
        }

        static Button Knob(string name, Transform parent, Vector2 anchor, Vector2 at, float size, Sprite icon)
        {
            Button button = Plate(name, parent, anchor, at, Vector2.one * size, string.Empty, 20, Night, out Text text);
            Object.DestroyImmediate(text.gameObject);
            Icon(button.transform, icon, Middle, Vector2.zero, size * 0.66f);
            return button;
        }

        static void Icon(Transform parent, Sprite icon, Vector2 anchor, Vector2 at, float size)
        {
            RectTransform rect = Rect("Icon", parent, anchor, anchor, at, Vector2.one * size);
            rect.pivot = Middle;
            Panel(rect, Color.white).sprite = icon;
        }

        static void Snow(Transform parent)
        {
            RectTransform rect = Rect("Snow", parent, Vector2.up, Vector2.one, Vector2.zero, new Vector2(-6f, 40f));
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, 12f);
            Image image = Panel(rect, Color.white);
            image.sprite = snow;
            // The drips repeat instead of getting stretched.
            image.type = Image.Type.Tiled;
            image.pixelsPerUnitMultiplier = 128f / rect.rect.height;
        }

        static Image Sliced(RectTransform rect, Color colour)
        {
            Image image = Panel(rect, colour);
            image.sprite = round;
            image.type = Image.Type.Sliced;
            return image;
        }

        static RectTransform Rect(string name, Transform parent, Vector2 min, Vector2 max, Vector2 at, Vector2 size) => ArenaBuilder.Rect(name, parent, min, max, at, size);
        static Image Panel(RectTransform rect, Color colour) => ArenaBuilder.Panel(rect, colour);
        static Text Label(string name, Transform parent, Vector2 anchor, Vector2 at, Vector2 size, int letters, TextAnchor align) => ArenaBuilder.Label(name, parent, anchor, at, size, letters, align);

        static void Set(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void Set(Object target, string field, Object[] values)
        {
            var so = new SerializedObject(target);
            SerializedProperty list = so.FindProperty(field);
            list.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------- Pictures ----------

        static Sprite Picture(string name)
        {
            string path = $"{Folder}/{name}.png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.maxTextureSize = 2048;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.crunchedCompression = true;
            importer.compressionQuality = 85;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static void Pictures()
        {
            Directory.CreateDirectory(Folder);
            round = Draw("Plate", 64, 22, (x, y) => (Mathf.Lerp(0.78f, 1f, y / 64f), Box(x, y, 64f, 64f, 20f)));
            frame = Draw("Frame", 64, 24, (x, y) => (1f, Mathf.Abs(Box(x, y, 64f, 64f, 20f) + 2.5f) - 2.5f));
            soft = Draw("Soft", 64, 0, (x, y) =>
            {
                float t = Mathf.Clamp01(1f - new Vector2(x - 32f, y - 32f).magnitude / 32f);
                return (1f, 0.5f - t * t * (3f - 2f * t));
            });
            // Snow that lies on top of a plate: flat above, with soft drips below. The middle part repeats, so its waves fit.
            const float wave = 2f * Mathf.PI / 216f;
            snow = Draw("Snow", 256, 128, new Vector4(20f, 0f, 20f, 0f), (x, y) =>
            {
                float low = 62f + 20f * Mathf.Sin(x * wave * 2f) + 13f * Mathf.Sin(x * wave + 1f) + 7f * Mathf.Sin(x * wave * 3f + 2f), end = Mathf.Min(x, 256f - x);
                float edge = Mathf.Max(low - y, y - 122f);
                float curve = 20f - end;
                if (curve > 0f) edge = Mathf.Max(edge, new Vector2(curve, Mathf.Abs(y - 100f)).magnitude - 21f);
                return (Mathf.Lerp(0.84f, 1f, Mathf.InverseLerp(low, low + 18f, y)), edge * 0.5f);
            });
            gear = Draw("Gear", 128, 0, (x, y) =>
            {
                var p = new Vector2(x - 64f, y - 64f);
                float turn = Mathf.Atan2(p.y, p.x) * 8f / (2f * Mathf.PI), tooth = Mathf.Abs(turn - Mathf.Round(turn));
                float outer = p.magnitude - Mathf.Lerp(58f, 42f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, 0.3f, tooth)));
                return (1f, Mathf.Max(outer, 19f - p.magnitude));
            });
            person = Draw("Person", 128, 0, (x, y) =>
            {
                float head = new Vector2(x - 64f, y - 86f).magnitude - 27f;
                float body = Mathf.Max(new Vector2((x - 64f) * 0.95f, y - 6f).magnitude - 48f, 8f - y);
                return (1f, Mathf.Min(head, body));
            });
        }

        /// <summary>How far a point is outside a rounded box.</summary>
        static float Box(float x, float y, float w, float h, float corner)
        {
            var q = new Vector2(Mathf.Abs(x - w * 0.5f) - w * 0.5f + corner + 1f, Mathf.Abs(y - h * 0.5f) - h * 0.5f + corner + 1f);
            return Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(0f, Mathf.Max(q.x, q.y)) - corner;
        }

        /// <param name="shape">For a point: how bright it is, and how many pixels it is outside the shape.</param>
        static Sprite Draw(string name, int side, int border, Func<float, float, (float light, float outside)> shape) => Draw(name, side, side, Vector4.one * border, shape);

        static Sprite Draw(string name, int wide, int high, Vector4 border, Func<float, float, (float light, float outside)> shape)
        {
            var picture = new Texture2D(wide, high, TextureFormat.RGBA32, false);
            picture.SetPixels32(Enumerable.Range(0, wide * high).Select(i =>
            {
                (float light, float outside) = shape(i % wide + 0.5f, i / wide + 0.5f);
                return (Color32)new Color(light, light, light, Mathf.Clamp01(0.5f - outside));
            }).ToArray());
            string path = $"{Folder}/{name}.png";
            File.WriteAllBytes(path, picture.EncodeToPNG());
            Object.DestroyImmediate(picture);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.spriteBorder = border;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
