using UnityEngine;
using UnityEngine.UI;

public class PlayerHUD : MonoBehaviour
{
    [SerializeField] private FirstPersonWalker walker;
    [SerializeField] private RectTransform stanceFillRect;
    [SerializeField] private RectTransform staminaFillRect;
    [SerializeField] private Image staminaFillImage;
    [SerializeField] private RectTransform healthFillRect;
    [SerializeField] private Text healthText;
    [SerializeField] private Text statusText;
    [SerializeField] private float stanceMaxHeight = 86f;
    [SerializeField] private float staminaMaxWidth = 304f;
    [SerializeField] private float healthMaxWidth = 384f;
    [SerializeField] private Color staminaColor = new Color(0.45f, 0.63f, 0.38f, 0.92f);
    [SerializeField] private Color lowStaminaColor = new Color(0.72f, 0.27f, 0.24f, 0.92f);

    [Header("Style HUD (Top Right)")]
    [SerializeField] private RectTransform styleRoot;
    [SerializeField] private Text styleRankText;
    [SerializeField] private Text styleScoreText;
    [SerializeField] private Text styleFeedText;
    [SerializeField] private Text stylePopupText;
    [SerializeField] private RectTransform styleTimerFillRect;
    [SerializeField] private Image styleTimerFillImage;
    [SerializeField] private float styleTimerMaxWidth = 220f;
    [SerializeField] private float styleDecaySeconds = 4.5f;

    [Header("Hit Effects")]
    [SerializeField] private RectTransform hitmarkerRoot;
    [SerializeField] private Image[] hitmarkerLines;
    [SerializeField] private Image screenFlashImage;
    [SerializeField] private Sprite[] mlgSprites;
    [SerializeField] private AudioClip mlgSoundClip;

    private float statusTimer;
    private float statusAlpha;

    private int stylePoints;
    private float displayedPoints;
    private int styleCombo;
    private int prevRankIdx;
    private float styleMeter;
    private float styleDecayTimer;
    private float activeDecayDuration = 4.5f;
    private float rankPunchScale = 1f;
    private float rankPunchVel;
    private float rankShakeTimer;
    private float scorePunchScale = 1f;
    private float popupTimer;
    private Vector2 popupBasePos;
    private float hitmarkerTimer;
    private float hitmarkerScale = 1f;
    private float hitmarkerTilt;
    private Color hitmarkerColor = Color.white;
    private float flashAlpha;
    private Color flashColor = Color.white;
    private float styleAlpha;

    private RectTransform mlgRoot;
    private Text mlgOohText;
    private Text[] mlgTags;
    private Vector2[] mlgTagVel;
    private float[] mlgTagRotSpeed;
    private Image[] mlgSpriteImgs;
    private Vector2[] mlgSpriteVel;
    private float[] mlgSpriteRotSpeed;
    private float mlgTimer;
    private float activeMlgDuration = 3.8f;
    private float mlgDuration = 3.8f;
    private bool mlgColorCorrectionActive;
    private Color persistentGradeColor = new Color(1f, 0.35f, 0.72f, 0.09f);
    private AudioSource mlgAudio;
    private AudioClip airhornClip;

    private static readonly string[] MlgPhrases =
    {
        "MOM GET THE CAMERA",
        "360 NO SCOPE",
        "GET REKT M8",
        "SAMPLE TEXT",
        "WOMBO COMBO",
        "ILLUMINATI CONFIRMED",
        "DAMN SON",
        "GG EZ",
        "xX_SSS_Xx",
        "FAZE UP",
        "420 BLAZE IT",
        "OH BABY A TRIPLE"
    };

    private static readonly string[] RankLetters = { "D", "C", "B", "A", "S", "SS", "SSS" };
    private static readonly string[] RankTitles = { "DULL", "CRISP", "BRUTAL", "ANARCHY", "SAVAGE", "SINSATIONAL", "SSSICK" };
    private static readonly float[] RankThresholds = { 0f, 1.5f, 3.5f, 6.0f, 9.0f, 12.5f, 16.5f };
    private const float MaxStyleMeter = 19.0f;
    private static readonly Color[] RankColors =
    {
        new Color(0.72f, 0.72f, 0.72f, 1f),
        new Color(0.48f, 0.85f, 0.50f, 1f),
        new Color(0.32f, 0.78f, 0.96f, 1f),
        new Color(0.98f, 0.84f, 0.28f, 1f),
        new Color(1.00f, 0.55f, 0.18f, 1f),
        new Color(0.96f, 0.26f, 0.24f, 1f),
        new Color(1.00f, 0.30f, 0.78f, 1f)
    };

    private void Awake()
    {
        Color c = statusText.color;
        c.a = 0f;
        statusText.color = c;

        if (stylePopupText != null)
        {
            popupBasePos = stylePopupText.rectTransform.anchoredPosition;
            SetGraphicAlpha(stylePopupText, 0f);
        }

        if (styleRoot != null)
            SetStyleAlpha(0f);

        if (hitmarkerLines != null)
        {
            for (int i = 0; i < hitmarkerLines.Length; i++)
            {
                if (hitmarkerLines[i] != null)
                    SetGraphicAlpha(hitmarkerLines[i], 0f);
            }
        }

        if (screenFlashImage != null)
            SetGraphicAlpha(screenFlashImage, 0f);
    }

    public void ShowStatus(string message, float duration = 2.2f)
    {
        statusText.text = message;
        statusTimer = duration;
        statusAlpha = 1f;
        SetGraphicAlpha(statusText, 1f);
    }

    public void RegisterHit(bool headshot, bool killed)
    {
        styleCombo++;
        int mult = Mathf.Clamp(1 + styleCombo / 3, 1, 6);
        int gain;
        string label;

        if (killed && headshot)
        {
            gain = 500 * mult;
            label = $"HEADSHOT KILL  +{gain}";
            styleMeter = Mathf.Min(MaxStyleMeter, styleMeter + 1.35f);
            hitmarkerColor = new Color(1f, 0.22f, 0.18f, 1f);
            hitmarkerScale = 1.75f;
            hitmarkerTilt = Random.value < 0.5f ? -14f : 14f;
            hitmarkerTimer = 0.28f;
            flashColor = new Color(1f, 0.78f, 0.24f, 1f);
            flashAlpha = 0.24f;
            rankPunchVel += 9.5f;
            rankShakeTimer = 0.24f;
            scorePunchScale = 1.28f;
        }
        else if (headshot)
        {
            gain = 250 * mult;
            label = $"HEADSHOT  +{gain}";
            styleMeter = Mathf.Min(MaxStyleMeter, styleMeter + 0.80f);
            hitmarkerColor = new Color(1f, 0.85f, 0.22f, 1f);
            hitmarkerScale = 1.50f;
            hitmarkerTilt = Random.value < 0.5f ? -10f : 10f;
            hitmarkerTimer = 0.24f;
            flashColor = new Color(1f, 0.88f, 0.42f, 1f);
            flashAlpha = 0.16f;
            rankPunchVel += 7.0f;
            rankShakeTimer = 0.18f;
            scorePunchScale = 1.18f;
        }
        else if (killed)
        {
            gain = 180 * mult;
            label = $"KILL  +{gain}";
            styleMeter = Mathf.Min(MaxStyleMeter, styleMeter + 0.70f);
            hitmarkerColor = new Color(0.96f, 0.26f, 0.22f, 1f);
            hitmarkerScale = 1.38f;
            hitmarkerTilt = Random.value < 0.5f ? -6f : 6f;
            hitmarkerTimer = 0.22f;
            flashColor = new Color(0.95f, 0.25f, 0.20f, 1f);
            flashAlpha = 0.15f;
            rankPunchVel += 5.5f;
            rankShakeTimer = 0.14f;
            scorePunchScale = 1.15f;
        }
        else
        {
            gain = 45 * mult;
            label = $"HIT  +{gain}";
            styleMeter = Mathf.Min(MaxStyleMeter, styleMeter + 0.18f);
            hitmarkerColor = new Color(0.96f, 0.96f, 0.94f, 1f);
            hitmarkerScale = 1.15f;
            hitmarkerTilt = 0f;
            hitmarkerTimer = 0.14f;
            rankPunchVel += 2.6f;
            scorePunchScale = 1.07f;
        }

        stylePoints += gain;

        int newRank = GetRankIndex(styleMeter);
        bool rankedUp = newRank > prevRankIdx;
        if (rankedUp)
        {
            rankPunchVel += 12f;
            rankShakeTimer = 0.34f;
            flashColor = RankColors[newRank];
            flashAlpha = Mathf.Max(flashAlpha, 0.26f);
            label = $"RANK {RankLetters[newRank]}!  {label}";

            if (newRank == RankLetters.Length - 1)
                TriggerMlgMode();
        }
        prevRankIdx = newRank;

        activeDecayDuration = Mathf.Lerp(styleDecaySeconds, 2.2f, newRank / 6f);
        styleDecayTimer = activeDecayDuration;
        styleAlpha = 1f;

        if (styleFeedText != null)
            styleFeedText.text = mult > 1 ? $"{RankTitles[newRank]}  x{mult} ({styleCombo})" : RankTitles[newRank];

        if (stylePopupText != null)
        {
            stylePopupText.text = label;
            stylePopupText.color = rankedUp
                ? RankColors[newRank]
                : (headshot ? new Color(1f, 0.88f, 0.26f, 1f) : new Color(0.95f, 0.95f, 0.92f, 1f));
            stylePopupText.rectTransform.anchoredPosition = popupBasePos;
            popupTimer = rankedUp ? 1.2f : 0.95f;
        }
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;

        float h = Mathf.Lerp(0.35f, 1f, walker.StanceHeightNormalized) * stanceMaxHeight;
        stanceFillRect.sizeDelta = new Vector2(stanceFillRect.sizeDelta.x, h);

        staminaFillRect.sizeDelta = new Vector2(staminaMaxWidth * Mathf.Clamp01(walker.StaminaNormalized), staminaFillRect.sizeDelta.y);
        if (healthFillRect != null)
            healthFillRect.sizeDelta = new Vector2(healthMaxWidth * Mathf.Clamp01(walker.HealthNormalized), healthFillRect.sizeDelta.y);
        if (healthText != null)
        {
            int hp = Mathf.CeilToInt(walker.CurrentHealth);
            int maxHp = Mathf.CeilToInt(walker.MaxHealth);
            healthText.text = $"HP  {hp} / {maxHp}";
        }
        Color target = walker.IsLowStamina ? lowStaminaColor : staminaColor;
        staminaFillImage.color = Color.Lerp(staminaFillImage.color, target, dt * 20f);

        if (statusTimer > 0f)
        {
            statusTimer -= dt;
            float targetAlpha = statusTimer > 0.4f ? 1f : 0f;
            float speed = statusTimer > 0.4f ? 12f : 4f;
            statusAlpha = Mathf.MoveTowards(statusAlpha, targetAlpha, dt * speed);
            SetGraphicAlpha(statusText, statusAlpha);
        }
        else if (statusAlpha > 0f)
        {
            statusAlpha = Mathf.MoveTowards(statusAlpha, 0f, dt * 4f);
            SetGraphicAlpha(statusText, statusAlpha);
        }

        UpdateStyleHUD(dt);
        UpdateHitEffects(dt);
        UpdateMlgOverlay(dt);
    }

    private void UpdateStyleHUD(float dt)
    {
        if (styleRoot == null)
            return;

        if (styleDecayTimer > 0f)
        {
            styleDecayTimer -= dt;
            if (styleDecayTimer <= 0f)
            {
                styleCombo = 0;
                styleMeter = Mathf.Max(0f, styleMeter - 1.8f);
                prevRankIdx = GetRankIndex(styleMeter);
                if (styleMeter > 0.05f)
                {
                    activeDecayDuration = Mathf.Lerp(styleDecaySeconds * 0.7f, 1.8f, prevRankIdx / 6f);
                    styleDecayTimer = activeDecayDuration;
                }
            }
        }
        else if (styleMeter > 0f)
        {
            styleMeter = Mathf.Max(0f, styleMeter - dt * 1.4f);
            prevRankIdx = GetRankIndex(styleMeter);
        }

        float targetAlpha = (styleDecayTimer > 0f || styleMeter > 0.05f) ? 1f : 0f;
        styleAlpha = Mathf.MoveTowards(styleAlpha, targetAlpha, dt * (targetAlpha > styleAlpha ? 12f : 2.2f));
        SetStyleAlpha(styleAlpha);

        int rankIdx = GetRankIndex(styleMeter);
        Color rankCol = RankColors[rankIdx];
        if (rankIdx == RankLetters.Length - 1)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 12f);
            rankCol = Color.Lerp(RankColors[5], RankColors[6], pulse);
        }

        float springDt = Mathf.Min(dt, 0.033f);
        float accel = -150f * (rankPunchScale - 1f) - 13f * rankPunchVel;
        rankPunchVel += accel * springDt;
        rankPunchScale += rankPunchVel * springDt;

        float rankAngle = 0f;
        if (rankShakeTimer > 0f)
        {
            rankShakeTimer -= dt;
            rankAngle = Mathf.Sin(Time.time * 58f) * 10f * Mathf.Clamp01(rankShakeTimer / 0.25f);
        }
        else if (rankIdx >= 4)
        {
            rankAngle = Mathf.Sin(Time.time * (5f + rankIdx * 2f)) * (rankIdx - 3) * 1.4f;
        }

        if (styleRankText != null)
        {
            styleRankText.text = RankLetters[rankIdx];
            Color rc = rankCol;
            rc.a = styleAlpha;
            styleRankText.color = rc;
            styleRankText.rectTransform.localScale = Vector3.one * Mathf.Clamp(rankPunchScale, 0.85f, 1.9f);
            styleRankText.rectTransform.localRotation = Quaternion.Euler(0f, 0f, rankAngle);
        }

        displayedPoints = Mathf.MoveTowards(displayedPoints, stylePoints, Mathf.Max(600f, (stylePoints - displayedPoints) * 8f) * dt);
        scorePunchScale = Mathf.Lerp(scorePunchScale, 1f, 1f - Mathf.Exp(-14f * dt));
        if (styleScoreText != null)
        {
            styleScoreText.text = Mathf.RoundToInt(displayedPoints).ToString("N0");
            styleScoreText.rectTransform.localScale = Vector3.one * scorePunchScale;
        }

        if (styleFeedText != null)
        {
            Color fc = Color.Lerp(Color.white, rankCol, 0.65f);
            fc.a = styleAlpha * 0.92f;
            styleFeedText.color = fc;
        }

        if (styleTimerFillRect != null)
        {
            float fill01 = activeDecayDuration > 0f ? Mathf.Clamp01(styleDecayTimer / activeDecayDuration) : 0f;
            styleTimerFillRect.sizeDelta = new Vector2(styleTimerMaxWidth * fill01, styleTimerFillRect.sizeDelta.y);
        }

        if (styleTimerFillImage != null)
        {
            Color tc = rankCol;
            tc.a = styleAlpha * 0.92f;
            styleTimerFillImage.color = tc;
        }

        if (stylePopupText != null && popupTimer > 0f)
        {
            popupTimer -= dt;
            float p = 1f - Mathf.Clamp01(popupTimer / 0.95f);
            stylePopupText.rectTransform.anchoredPosition = popupBasePos + new Vector2(0f, p * 26f);
            Color pc = stylePopupText.color;
            pc.a = (1f - p * p) * styleAlpha;
            stylePopupText.color = pc;
        }
    }

    private void UpdateHitEffects(float dt)
    {
        if (hitmarkerRoot != null && hitmarkerLines != null)
        {
            if (hitmarkerTimer > 0f)
            {
                hitmarkerTimer -= dt;
                float lerp = 1f - Mathf.Exp(-18f * dt);
                hitmarkerScale = Mathf.Lerp(hitmarkerScale, 1f, lerp);
                hitmarkerTilt = Mathf.Lerp(hitmarkerTilt, 0f, lerp);
                float a = Mathf.Clamp01(hitmarkerTimer / 0.12f);
                hitmarkerRoot.localScale = Vector3.one * hitmarkerScale;
                hitmarkerRoot.localRotation = Quaternion.Euler(0f, 0f, hitmarkerTilt);
                for (int i = 0; i < hitmarkerLines.Length; i++)
                {
                    if (hitmarkerLines[i] != null)
                    {
                        Color hc = hitmarkerColor;
                        hc.a = a;
                        hitmarkerLines[i].color = hc;
                    }
                }
            }
            else
            {
                for (int i = 0; i < hitmarkerLines.Length; i++)
                {
                    if (hitmarkerLines[i] != null && hitmarkerLines[i].color.a > 0f)
                        SetGraphicAlpha(hitmarkerLines[i], 0f);
                }
            }
        }

        if (screenFlashImage != null && flashAlpha > 0.001f)
        {
            flashAlpha = Mathf.MoveTowards(flashAlpha, 0f, dt * 1.4f);
            Color fc = flashColor;
            fc.a = flashAlpha;
            screenFlashImage.color = fc;
        }
        else if (screenFlashImage != null && mlgColorCorrectionActive && mlgTimer <= 0f)
        {
            UpdatePersistentGrade(Time.time, dt);
        }
    }

    private void UpdatePersistentGrade(float time, float dt)
    {
        Color gc = Color.Lerp(
            persistentGradeColor,
            Color.HSVToRGB(Mathf.Repeat(time * 0.25f, 1f), 0.7f, 1f),
            0.35f);
        gc.a = persistentGradeColor.a;
        screenFlashImage.color = Color.Lerp(screenFlashImage.color, gc, 1f - Mathf.Exp(-6f * dt));
    }

    private void TriggerMlgMode()
    {
        EnsureMlgOverlay();
        activeMlgDuration = mlgSoundClip != null ? Mathf.Max(mlgDuration, mlgSoundClip.length) : mlgDuration;
        mlgTimer = activeMlgDuration;
        mlgColorCorrectionActive = true;
        mlgRoot.gameObject.SetActive(true);

        for (int i = 0; i < mlgTags.Length; i++)
        {
            float x = Random.Range(-740f, 740f);
            float y = Random.Range(-400f, 400f);
            mlgTags[i].rectTransform.anchoredPosition = new Vector2(x, y);
            mlgTags[i].rectTransform.localScale = Vector3.one * Random.Range(0.9f, 1.45f);
            mlgTagVel[i] = new Vector2(Random.Range(-180f, 180f), Random.Range(-140f, 140f));
            mlgTagRotSpeed[i] = Random.Range(-120f, 120f);
        }

        if (mlgSpriteImgs != null)
        {
            for (int i = 0; i < mlgSpriteImgs.Length; i++)
            {
                float x = Random.Range(-720f, 720f);
                float y = Random.Range(-360f, 360f);
                mlgSpriteImgs[i].rectTransform.anchoredPosition = new Vector2(x, y);
                mlgSpriteImgs[i].rectTransform.localScale = Vector3.one * Random.Range(0.75f, 1.35f);
                mlgSpriteVel[i] = new Vector2(Random.Range(-210f, 210f), Random.Range(-160f, 160f));
                mlgSpriteRotSpeed[i] = Random.Range(-150f, 150f);
            }
        }

        AudioClip clipToPlay = mlgSoundClip != null ? mlgSoundClip : airhornClip;
        if (clipToPlay != null)
            mlgAudio.PlayOneShot(clipToPlay, 0.85f);
    }

    private void EnsureMlgOverlay()
    {
        if (mlgRoot != null)
            return;

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        GameObject rootObj = new GameObject("MLG_Overlay");
        mlgRoot = rootObj.AddComponent<RectTransform>();
        mlgRoot.SetParent(transform, false);
        mlgRoot.anchorMin = Vector2.zero;
        mlgRoot.anchorMax = Vector2.one;
        mlgRoot.offsetMin = Vector2.zero;
        mlgRoot.offsetMax = Vector2.zero;

        GameObject oohObj = new GameObject("MLG_OOH");
        mlgOohText = oohObj.AddComponent<Text>();
        mlgOohText.rectTransform.SetParent(mlgRoot, false);
        mlgOohText.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
        mlgOohText.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        mlgOohText.rectTransform.anchoredPosition = new Vector2(0f, 220f);
        mlgOohText.rectTransform.sizeDelta = new Vector2(1400f, 160f);
        mlgOohText.font = font;
        mlgOohText.fontSize = 96;
        mlgOohText.fontStyle = FontStyle.Bold;
        mlgOohText.alignment = TextAnchor.MiddleCenter;
        mlgOohText.text = "OHHHHHHHHHHH!!";
        mlgOohText.raycastTarget = false;
        Shadow oohShadow = oohObj.AddComponent<Shadow>();
        oohShadow.effectColor = Color.black;
        oohShadow.effectDistance = new Vector2(4f, -4f);

        mlgTags = new Text[MlgPhrases.Length];
        mlgTagVel = new Vector2[MlgPhrases.Length];
        mlgTagRotSpeed = new float[MlgPhrases.Length];
        for (int i = 0; i < MlgPhrases.Length; i++)
        {
            GameObject tagObj = new GameObject("MLG_Tag_" + i);
            Text t = tagObj.AddComponent<Text>();
            t.rectTransform.SetParent(mlgRoot, false);
            t.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            t.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            t.rectTransform.sizeDelta = new Vector2(560f, 64f);
            t.font = font;
            t.fontSize = i % 3 == 0 ? 44 : 34;
            t.fontStyle = FontStyle.Bold;
            t.alignment = TextAnchor.MiddleCenter;
            t.text = MlgPhrases[i];
            t.raycastTarget = false;
            Shadow sh = tagObj.AddComponent<Shadow>();
            sh.effectColor = Color.black;
            sh.effectDistance = new Vector2(3f, -3f);
            mlgTags[i] = t;
        }

        if (mlgSprites != null && mlgSprites.Length > 0)
        {
            int count = mlgSprites.Length * 2;
            mlgSpriteImgs = new Image[count];
            mlgSpriteVel = new Vector2[count];
            mlgSpriteRotSpeed = new float[count];
            for (int i = 0; i < count; i++)
            {
                Sprite sp = mlgSprites[i % mlgSprites.Length];
                GameObject imgObj = new GameObject("MLG_Sprite_" + i);
                Image img = imgObj.AddComponent<Image>();
                img.rectTransform.SetParent(mlgRoot, false);
                img.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
                img.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                img.rectTransform.sizeDelta = new Vector2(210f, 210f);
                img.sprite = sp;
                img.preserveAspect = true;
                img.raycastTarget = false;
                mlgSpriteImgs[i] = img;
            }
        }

        mlgAudio = gameObject.AddComponent<AudioSource>();
        mlgAudio.playOnAwake = false;
        mlgAudio.spatialBlend = 0f;
        if (mlgSoundClip == null)
            airhornClip = BuildAirhornClip();
    }

    private void UpdateMlgOverlay(float dt)
    {
        if (mlgRoot == null || mlgTimer <= 0f)
            return;

        mlgTimer -= dt;
        if (mlgTimer <= 0f)
        {
            mlgRoot.gameObject.SetActive(false);
            return;
        }

        float t = Time.time;
        float fade = Mathf.Clamp01(mlgTimer / 0.65f);

        Color rainbow = Color.HSVToRGB(Mathf.Repeat(t * 2.4f, 1f), 0.92f, 1f);
        rainbow.a = fade;
        mlgOohText.color = rainbow;
        float punch = 1f + Mathf.Abs(Mathf.Sin(t * 14f)) * 0.22f;
        mlgOohText.rectTransform.localScale = Vector3.one * punch;
        mlgOohText.rectTransform.anchoredPosition = new Vector2(
            Mathf.Sin(t * 47f) * 18f,
            220f + Mathf.Cos(t * 53f) * 14f);
        mlgOohText.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 21f) * 6f);

        for (int i = 0; i < mlgTags.Length; i++)
        {
            StepBouncingRect(mlgTags[i].rectTransform, ref mlgTagVel[i], mlgTagRotSpeed[i], 820f, 440f, dt);

            Color c = Color.HSVToRGB(Mathf.Repeat(t * 1.6f + i * 0.13f, 1f), 0.9f, 1f);
            c.a = fade * 0.92f;
            mlgTags[i].color = c;
        }

        if (mlgSpriteImgs != null)
        {
            for (int i = 0; i < mlgSpriteImgs.Length; i++)
            {
                RectTransform rt = mlgSpriteImgs[i].rectTransform;
                StepBouncingRect(rt, ref mlgSpriteVel[i], mlgSpriteRotSpeed[i], 820f, 420f, dt);
                float pulse = 1f + Mathf.Abs(Mathf.Sin(t * 9f + i)) * 0.25f;
                rt.localScale = Vector3.one * pulse;

                Color sc = Color.white;
                sc.a = fade * 0.95f;
                mlgSpriteImgs[i].color = sc;
            }
        }

        if (screenFlashImage != null)
        {
            if (mlgTimer > activeMlgDuration - 0.75f)
            {
                Color fc = Color.HSVToRGB(Mathf.Repeat(t * 6f, 1f), 0.85f, 1f);
                fc.a = (0.14f + 0.08f * Mathf.Sin(t * 36f)) * fade;
                screenFlashImage.color = fc;
            }
            else if (flashAlpha <= 0.001f)
            {
                UpdatePersistentGrade(t, dt);
            }
        }
    }

    private static void StepBouncingRect(RectTransform rt, ref Vector2 vel, float rotSpeed, float maxX, float maxY, float dt)
    {
        Vector2 pos = rt.anchoredPosition + vel * dt;
        if (pos.x < -maxX || pos.x > maxX)
        {
            vel.x = -vel.x;
            pos.x = Mathf.Clamp(pos.x, -maxX, maxX);
        }
        if (pos.y < -maxY || pos.y > maxY)
        {
            vel.y = -vel.y;
            pos.y = Mathf.Clamp(pos.y, -maxY, maxY);
        }
        rt.anchoredPosition = pos;
        rt.Rotate(0f, 0f, rotSpeed * dt);
    }

    private static AudioClip BuildAirhornClip()
    {
        int sampleRate = 22050;
        float duration = 1.15f;
        int totalSamples = Mathf.CeilToInt(sampleRate * duration);
        float[] data = new float[totalSamples];
        float[] freqs = { 349.23f, 440.0f, 523.25f, 351.8f, 526.0f };

        for (int i = 0; i < totalSamples; i++)
        {
            float t = i / (float)sampleRate;
            float env = 0f;
            if (t < 0.14f) env = 1f;
            else if (t >= 0.18f && t < 0.32f) env = 1f;
            else if (t >= 0.36f && t < 1.05f) env = Mathf.Clamp01((1.05f - t) / 0.25f);

            float sum = 0f;
            for (int f = 0; f < freqs.Length; f++)
            {
                float phase = Mathf.Repeat(t * freqs[f], 1f);
                sum += (phase * 2f - 1f);
            }
            data[i] = Mathf.Clamp((sum / freqs.Length) * env * 0.48f, -0.95f, 0.95f);
        }

        AudioClip clip = AudioClip.Create("MLG_Airhorn", totalSamples, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static int GetRankIndex(float meter)
    {
        for (int i = RankThresholds.Length - 1; i >= 0; i--)
        {
            if (meter >= RankThresholds[i])
                return i;
        }
        return 0;
    }

    private void SetStyleAlpha(float alpha)
    {
        if (styleScoreText != null) SetGraphicAlpha(styleScoreText, alpha);
        if (styleFeedText != null) SetGraphicAlpha(styleFeedText, alpha * 0.9f);
    }

    private static void SetGraphicAlpha(Graphic g, float alpha)
    {
        Color c = g.color;
        c.a = alpha;
        g.color = c;
    }
}
