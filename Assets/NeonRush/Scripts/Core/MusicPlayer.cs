using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace NeonRush
{
    /// <summary>
    /// Музыка игрока: играет всё, что лежит в папке Music рядом с игрой (mp3, ogg, wav).
    /// N — следующий трек, B — предыдущий, V — выключить / включить.
    /// </summary>
    public class MusicPlayer : MonoBehaviour
    {
        public static MusicPlayer I { get; private set; }

        AudioSource _src;
        readonly List<string> _files = new List<string>();
        int _index = -1;
        bool _loading;
        int _failed;

        public string Now { get; private set; } = "";
        public float ShownAt { get; private set; } = -100f;
        public int Count => _files.Count;
        public bool Playing => _src != null && _src.isPlaying;
        public float Length => _src != null && _src.clip != null ? _src.clip.length : 0f;
        public static string Folder => Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Music");

        public static void Ensure()
        {
            if (I != null) return;
            var go = new GameObject("Music");
            DontDestroyOnLoad(go);
            I = go.AddComponent<MusicPlayer>();
        }

        void Awake()
        {
            _src = gameObject.AddComponent<AudioSource>();
            _src.volume = SaveSystem.Data.musicVol;
            _src.spatialBlend = 0f;
            _src.ignoreListenerPause = true;
            _src.mute = SaveSystem.Data.musicOff;
            try
            {
                Directory.CreateDirectory(Folder);
                string note = Path.Combine(Folder, "КИДАЙ ТРЕКИ СЮДА.txt");
                if (!File.Exists(note))
                    File.WriteAllText(note, "Положи в эту папку свои треки (mp3, ogg или wav) и перезапусти игру.\r\n" +
                                            "В игре: N — следующий трек, B — предыдущий, V — выключить музыку.\r\n", new UTF8Encoding(true));
                foreach (var f in Directory.GetFiles(Folder, "*.*", SearchOption.AllDirectories))
                {
                    string ext = Path.GetExtension(f).ToLowerInvariant();
                    if (ext == ".mp3" || ext == ".ogg" || ext == ".wav") _files.Add(f);
                }
                _files.Sort(StringComparer.CurrentCultureIgnoreCase);
            }
            catch (Exception e)
            {
                Debug.LogWarning("Neon Rush: папка с музыкой недоступна: " + e.Message);
            }
            if (_files.Count > 0) Play(UnityEngine.Random.Range(0, _files.Count));
        }

        void Update()
        {
            _src.volume = SaveSystem.Data.musicVol;
            _src.mute = SaveSystem.Data.musicOff;
            if (GameInput.MusicToggle)
            {
                bool off = GameVolume.Get(0) > 0f;
                SaveSystem.Data.musicOff = _src.mute = off;
                if (!off && SaveSystem.Data.musicVol <= 0f) SaveSystem.Data.musicVol = 0.5f;
                SaveSystem.Save();
                Note(_src.mute ? "музыка выключена" : Title());
            }
            int sens = GameInput.SteerSens;
            if (sens != 0)
            {
                var d = SaveSystem.Data;
                d.steerSens = Mathf.Clamp(d.steerSens + sens, -2, 2);
                SaveSystem.Save();
                Note($"чувствительность руля: {d.steerSens + 3} из 5");
            }
            if (_files.Count == 0)
            {
                if (GameInput.NextTrack || GameInput.PrevTrack) Note("нет треков — положи mp3 в папку Music рядом с игрой");
                return;
            }
            if (GameInput.NextTrack) Play(_index + 1);
            else if (GameInput.PrevTrack) Play(_index - 1);
            else if (!_loading && _failed < _files.Count && _src.clip != null && !_src.isPlaying && Application.isFocused) Play(_index + 1);
        }

        public void Next() => Play(_index + 1);

        string Title() => _index >= 0 && _index < _files.Count ? Path.GetFileNameWithoutExtension(_files[_index]) : "";

        /// <summary>Короткая надпись в правом верхнем углу.</summary>
        public void Note(string s)
        {
            Now = s;
            ShownAt = Time.unscaledTime;
        }

        void Play(int i)
        {
            if (_files.Count == 0) return;
            _index = (i % _files.Count + _files.Count) % _files.Count;
            StopAllCoroutines();
            StartCoroutine(Load(_files[_index]));
        }

        IEnumerator Load(string path)
        {
            _loading = true;
            Note(Title());
            string ext = Path.GetExtension(path).ToLowerInvariant();
            var type = ext == ".mp3" ? AudioType.MPEG : ext == ".ogg" ? AudioType.OGGVORBIS : AudioType.WAV;
            using (var req = UnityWebRequestMultimedia.GetAudioClip(new Uri(path).AbsoluteUri, type))
            {
                ((DownloadHandlerAudioClip)req.downloadHandler).streamAudio = true;
                yield return req.SendWebRequest();
                AudioClip clip = null;
                if (req.result == UnityWebRequest.Result.Success)
                {
                    try { clip = DownloadHandlerAudioClip.GetContent(req); }
                    catch (Exception e) { Debug.LogWarning("Neon Rush: трек не открылся: " + e.Message); }
                }
                if (clip != null)
                {
                    var old = _src.clip;
                    _src.Stop();
                    _src.clip = clip;
                    _src.Play();
                    if (old != null) Destroy(old);
                    _failed = 0;
                    _loading = false;
                    yield break;
                }
            }
            Debug.LogWarning("Neon Rush: не удалось открыть трек " + path);
            _failed++;
            _loading = false;
            if (_failed < _files.Count) Play(_index + 1);
            else Note("не получилось открыть треки из папки Music");
        }
    }
}
