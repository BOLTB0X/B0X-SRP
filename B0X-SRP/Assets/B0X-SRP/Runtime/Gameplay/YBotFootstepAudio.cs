using UnityEngine;

/// <summary>
/// YBot의 발걸음 소리를 재생하는 컴포넌트
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class YBotFootstepAudio : MonoBehaviour
{
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip walkingSound;
    [SerializeField] private AudioClip runningSound;
    [SerializeField] private AudioClip landingSound;
    [SerializeField, Range(0f, 1f)] private float volume = 0.8f;
    [SerializeField, Range(0f, 1f)] private float landingVolume = 0.8f;
    [SerializeField, Min(0.01f)] private float fadeDuration = 0.2f;

    private AudioClip pendingClip;
    private float targetVolume;
    private float landingProtectionUntil;

    private void Awake()
    {
        if (audioSource == null)
            audioSource = GetComponent<AudioSource>();
    }

    public void Tick(bool moving, bool running, bool grounded)
    {
        if (audioSource == null)
            return;

        if (Time.time < landingProtectionUntil)
            return;

        AudioClip requestedClip = moving && grounded
            ? (running ? runningSound : walkingSound)
            : null;

        if (requestedClip == null || volume <= 0f)
        {
            pendingClip = null;
            targetVolume = 0f;
        }
        else if (audioSource.isPlaying && audioSource.clip != requestedClip)
        {
            pendingClip = requestedClip;
            targetVolume = 0f;
        }
        else
        {
            pendingClip = null;
            if (!audioSource.isPlaying)
                PlayLoop(requestedClip);
            targetVolume = volume;
        }

        float fadeSpeed = Mathf.Max(volume, audioSource.volume) / fadeDuration;
        audioSource.volume = Mathf.MoveTowards(
            audioSource.volume,
            targetVolume,
            fadeSpeed * Time.deltaTime);

        if (targetVolume <= 0f && audioSource.volume <= 0.001f)
        {
            audioSource.Stop();
            audioSource.clip = null;

            if (pendingClip != null)
                PlayLoop(pendingClip);
        }
    }

    public void PlayLanding()
    {
        if (audioSource == null || landingSound == null || landingVolume <= 0f)
            return;

        audioSource.Stop();
        audioSource.clip = null;
        audioSource.loop = false;
        audioSource.volume = landingVolume;
        audioSource.PlayOneShot(landingSound, landingVolume);
        landingProtectionUntil = Time.time + Mathf.Max(landingSound.length + 0.05f, 0.1f);
        targetVolume = 0f;
        pendingClip = null;
    }

    [ContextMenu("Test Landing Sound")]
    private void TestLandingSound()
    {
        if (Application.isPlaying)
            PlayLanding();
    }

    private void PlayLoop(AudioClip clip)
    {
        audioSource.Stop();
        audioSource.clip = clip;
        audioSource.loop = true;
        audioSource.volume = 0f;
        audioSource.Play();
    }

    private void OnDisable()
    {
        if (audioSource == null)
            return;

        audioSource.Stop();
        audioSource.clip = null;
        audioSource.volume = 0f;
    }
}
