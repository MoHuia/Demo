using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;
using UnityEngine.Video;

// 原版空槽使用图集；已装备音擎使用客户端 Weapon/*.usm 中的原视频。
public sealed class EnginePreviewDisplay : MonoBehaviour
{
    [SerializeField] private Image ball;
    [SerializeField] private SpriteLoop loop;
    [SerializeField] private Sprite[] emptyFrames;
    [SerializeField] private Sprite[] emptyStartFrames;
    [FormerlySerializedAs("modelImage"), SerializeField] private RawImage videoImage;
    [SerializeField] private Image fallbackIcon;
    [SerializeField] private TMPro.TMP_Text equippedLevel;
    [SerializeField] private GameObject equippedLevelGroup;
    [SerializeField] private Image equippedRarity;
    [SerializeField] private Sprite rarityB, rarityS;

    private CharacterRuntimeData m_character;
    private EngineData m_displayed;
    private bool m_hasDisplay;
    private VideoPlayer m_video;
    private RenderTexture m_texture;

    public void Bind(CharacterRuntimeData character)
    {
        Unbind();
        m_character = character;
        if (character != null) character.Changed += Refresh;
        m_hasDisplay = false;
        Refresh(default);
    }

    public void Unbind()
    {
        if (m_character != null) m_character.Changed -= Refresh;
        m_character = null;
        StopVideo();
    }

    private void InitializeVideo()
    {
        if (m_video != null) return;
        m_video = GetComponent<VideoPlayer>();
        if (m_video == null) m_video = gameObject.AddComponent<VideoPlayer>();
        m_video.playOnAwake = false;
        m_video.source = VideoSource.VideoClip;
        m_video.renderMode = VideoRenderMode.RenderTexture;
        m_video.audioOutputMode = VideoAudioOutputMode.None;
        m_video.isLooping = true;
        m_video.waitForFirstFrame = true;
        // 角色面板暂停战斗时，展示视频仍按真实时间播放。
        m_video.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
        m_video.prepareCompleted += OnPrepared;
        m_video.frameReady += OnFrameReady;
        m_video.errorReceived += OnVideoError;
    }

    private void OnEnable()
    {
        m_hasDisplay = false;
        Refresh(default);
    }

    private void Refresh(CharacterStatsSnapshot stats)
    {
        if (ball == null || m_character == null || !isActiveAndEnabled) return;
        EngineData data = m_character.EquippedEngine;
        equippedLevelGroup.SetActive(data != null);
        if (data != null) equippedRarity.sprite = data.Id == "engine_default_001" ? rarityS : rarityB;
        if (equippedLevel != null)
            equippedLevel.text = data == null ? "未装备" : $"等级{(m_character.EquippedEngineItem != null ? m_character.EquippedEngineItem.Level : 0)} / 60";
        if (m_hasDisplay && data == m_displayed) return;
        m_hasDisplay = true;
        m_displayed = data;
        StopVideo();
        videoImage.gameObject.SetActive(true);
        ball.gameObject.SetActive(data == null);
        fallbackIcon.sprite = data != null ? data.Icon : null;
        fallbackIcon.gameObject.SetActive(data != null);
        if (data == null)
        {
            if (emptyStartFrames != null && emptyStartFrames.Length > 0)
                loop.Play(emptyStartFrames, false, () => loop.SetFrames(emptyFrames));
            else loop.SetFrames(emptyFrames);
            return;
        }
        if (data.PreviewVideo == null)
        {
            Debug.LogWarning($"音擎缺少原视频：{data.Id}", this);
            return;
        }
        InitializeVideo();
        VideoClip clip = data.PreviewVideo;
        if (m_texture == null || m_texture.width != clip.width || m_texture.height != clip.height)
        {
            ReleaseTexture();
            m_texture = new RenderTexture((int)clip.width, (int)clip.height, 0, RenderTextureFormat.ARGB32)
                { name = "音擎原视频", hideFlags = HideFlags.HideAndDontSave };
            m_texture.Create();
        }
        videoImage.texture = m_texture;
        m_video.targetTexture = m_texture;
        m_video.clip = clip;
        m_video.sendFrameReadyEvents = true;
        m_video.Prepare();
    }

    private bool IsCurrent(VideoPlayer player)
        => isActiveAndEnabled && m_character != null && m_displayed != null && player.clip == m_displayed.PreviewVideo;

    private void OnPrepared(VideoPlayer player)
    {
        if (IsCurrent(player)) player.Play();
    }

    private void OnFrameReady(VideoPlayer player, long frame)
    {
        if (!IsCurrent(player)) return;
        videoImage.enabled = true;
        fallbackIcon.gameObject.SetActive(false);
        player.sendFrameReadyEvents = false;
    }

    private void OnVideoError(VideoPlayer player, string message)
    {
        if (!IsCurrent(player)) return;
        videoImage.enabled = false;
        fallbackIcon.gameObject.SetActive(true);
        Debug.LogWarning($"音擎原视频播放失败：{m_displayed.Id}，{message}", this);
    }

    private void StopVideo()
    {
        if (m_video != null) m_video.Stop();
        if (videoImage != null) videoImage.enabled = false;
    }

    private void ReleaseTexture()
    {
        if (m_video != null) m_video.targetTexture = null;
        if (videoImage != null) videoImage.texture = null;
        if (m_texture == null) return;
        m_texture.Release();
        Destroy(m_texture);
        m_texture = null;
    }

    private void OnDisable() => StopVideo();

    private void OnDestroy()
    {
        Unbind();
        if (m_video != null)
        {
            m_video.prepareCompleted -= OnPrepared;
            m_video.frameReady -= OnFrameReady;
            m_video.errorReceived -= OnVideoError;
        }
        ReleaseTexture();
    }
}
