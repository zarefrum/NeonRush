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
    /// N — следующий трек, B — предыдущий, V — выключить / включить, TAB — список треков.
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
        /// <summary>Имя файла трека, который играет (для общей музыки в комнате).</summary>
        public string FileName => _index >= 0 && _index < _files.Count ? Path.GetFileName(_files[_index]) : "";
        /// <summary>Сколько секунд трека уже проиграно.</summary>
        public float Position => _src != null && _src.clip != null ? _src.time : 0f;
        float _seek = -1f, _seekStamp;
        bool _streamed; // трек читается потоком — перематывать его нельзя, только загрузить заново

        /// <summary>Есть ли такой трек в папке Music.</summary>
        public bool Has(string file) => !string.IsNullOrEmpty(file) && _files.Exists(f => Path.GetFileName(f) == file);

        /// <summary>В комнате у гостя: трек и место в нём задаёт хозяин.</summary>
        public static bool Synced => Room.IsClient && I != null && I.Has(Room.I.HostTrack);

        /// <summary>Играть тот же трек, что у хозяина, с того же места (если разошлись больше чем на 2 с).</summary>
        public void Follow(string file, float at)
        {
            int i = _files.FindIndex(f => Path.GetFileName(f) == file);
            if (i < 0) return;
            if (i == _index)
            {
                if (_loading || _src.clip == null) return;
                if (!_src.isPlaying) _src.Play();
                if (Mathf.Abs(_src.time - at) <= 2f || at >= _src.clip.length - 1f) return;
                if (!_streamed) { Seek(at); return; }
                // потоковый трек не перематывается — загрузим его так, чтобы можно было
                _seek = at;
                _seekStamp = Time.realtimeSinceStartup;
                Play(i);
                return;
            }
            _seek = at;
            _seekStamp = Time.realtimeSinceStartup;
            _failed = 0;
            Play(i);
        }

        void Seek(float t)
        {
            try { _src.time = Mathf.Clamp(t, 0f, Mathf.Max(0f, _src.clip.length - 1f)); }
            catch (Exception e) { Debug.LogWarning("Neon Rush: перемотка трека не вышла: " + e.Message); }
        }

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
            if (_files.Count > 0)
            {
                // продолжаем ту песню, что играла в прошлый раз
                int last = _files.FindIndex(f => Path.GetFileName(f) == SaveSystem.Data.track);
                Play(last >= 0 ? last : UnityEngine.Random.Range(0, _files.Count));
            }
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
            if (Synced) // в комнате треки переключает хозяин (если у гостя такого трека нет — играет своя музыка)
            {
                if (GameInput.NextTrack || GameInput.PrevTrack) Note("трек выбирает хозяин комнаты");
                return;
            }
            if (GameInput.NextTrack) Next();
            else if (GameInput.PrevTrack) Play(_index - 1);
            else if (!_loading && _failed < _files.Count && _src.clip != null && !_src.isPlaying && Application.isFocused) Next();
        }

/// <summary>Следующий трек: по списку или случайный (если включено «вперемешку»).</summary>
        public void Next()
        {
            if (!Shuffle || _files.Count < 2) { Play(_index + 1); return; }
            int i = UnityEngine.Random.Range(0, _files.Count - 1);
            Play(i >= _index ? i + 1 : i);
        }

        public int Index => _index;
        public string TitleOf(int i) => i >= 0 && i < _files.Count ? Path.GetFileNameWithoutExtension(_files[i]) : "";

        /// <summary>Включить трек номер i из списка (окно выбора трека).</summary>
        public void PlayAt(int i)
        {
            if (i < 0 || i >= _files.Count) return;
            _failed = 0;
            if (_src.mute)
            {
                SaveSystem.Data.musicOff = _src.mute = false;
                if (SaveSystem.Data.musicVol <= 0f) SaveSystem.Data.musicVol = 0.5f;
            }
            Play(i);
        }

        public bool Shuffle
        {
            get => SaveSystem.Data.shuffle;
            set { SaveSystem.Data.shuffle = value; SaveSystem.Save(); }
        }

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
            SaveSystem.Data.track = Path.GetFileName(_files[_index]);
            SaveSystem.Save();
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
                // гостю в комнате нужна перемотка (догнать музыку хозяина) — такой трек держим в памяти сжатым
                bool seekable = Room.IsClient;
                var dh = (DownloadHandlerAudioClip)req.downloadHandler;
                dh.streamAudio = !seekable;
                if (seekable) dh.compressed = true;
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
                    _streamed = !seekable;
                    _src.Play();
                    if (_seek >= 0f && Time.realtimeSinceStartup - _seekStamp < 20f)
                    {
                        float t = _seek + (Time.realtimeSinceStartup - _seekStamp);
                        _seek = -1f;
                        if (t > 1f && t < clip.length - 1f) Seek(t);
                    }
                    _seek = -1f;
                    if (old != null) Destroy(old);
                    Room.I?.MusicChanged();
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
