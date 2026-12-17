using Unity.Services.Apis;

namespace NeonRush
{
    /// <summary>
    /// Мультиплеер и аккаунты (Unity Gaming Services, пакет com.unity.services.apis + Unity Transport).
    /// Пока в OnlineConfig нет номера проекта Unity Cloud, кнопки комнат выключены, а игра работает как раньше.
    /// </summary>
    public static partial class Online
    {
        static IGameClient _client;

        /// <summary>Клиент сервисов Unity (вход, сохранения, Relay).</summary>
        public static IGameClient Client => _client ??= ApiService.CreateGameClient();

        /// <summary>Проект подключён к Unity Cloud.</summary>
        public static bool Configured => !string.IsNullOrEmpty(OnlineConfig.ProjectId);

        /// <summary>Можно создавать комнаты и входить по коду.</summary>
        public static bool Ready => Account.SignedIn && !(Room.I != null && Room.I.Busy);

        /// <summary>Что показать под кнопками комнат.</summary>
        public static string Status => !Account.SignedIn ? "Чтобы играть с друзьями, войди в аккаунт: кнопка «ВОЙТИ В АККАУНТ» вверху или клавиша L."
            : Room.Status != "" ? Room.Status : "Создай комнату и отправь друзьям код — или войди по коду друга.";

        public static void OpenHost() => Room.Host();
        public static void OpenJoin() => RoomCodeWindow.Open();
    }

    /// <summary>Номер проекта в Unity Cloud. Это не секрет: он есть в любой сборке игры.</summary>
    public static class OnlineConfig
    {
        public const string ProjectId = "424fb1b9-e725-47f6-af3c-aabfe4bc8485"; // проект «Neon Rush», организация zarefrum
        public const string Environment = "production";
    }
}
