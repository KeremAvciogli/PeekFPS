using System.ComponentModel;
using System.Globalization;

namespace FPSMonitor;

/// <summary>
/// UI translations. XAML binds to the indexer ({Binding [Key], Source={x:Static local:Lang.Current}}),
/// so changing the language updates every open window at once.
/// </summary>
public sealed class Lang : INotifyPropertyChanged
{
    /// <summary>Order matches the columns of the table below.</summary>
    public static readonly (string Code, string Name)[] Languages =
    [
        ("en", "English"), ("tr", "Türkçe"), ("de", "Deutsch"), ("es", "Español"), ("fr", "Français"),
        ("it", "Italiano"), ("pt", "Português"), ("ru", "Русский"), ("zh", "中文"), ("ja", "日本語"),
    ];

    public static Lang Current { get; } = new();

    int index;
    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action? Changed;

    public string Code => Languages[index].Code;
    public int Index => index;

    public string this[string key] => Text.TryGetValue(key, out var row) ? row[index] : key;

    public static string Get(string key, params object[] args) => string.Format(Current[key], args);

    public void Set(string? code)
    {
        index = Math.Max(0, Array.FindIndex(Languages, l => l.Code == code));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
        Changed?.Invoke();
    }

    /// <summary>Windows display language if we have it, otherwise English.</summary>
    public static string Detect(CultureInfo? culture = null)
    {
        var code = (culture ?? CultureInfo.CurrentUICulture).TwoLetterISOLanguageName;
        return Languages.Any(l => l.Code == code) ? code : "en";
    }

    // Columns: en, tr, de, es, fr, it, pt, ru, zh, ja
    public static readonly Dictionary<string, string[]> Text = new()
    {
        ["Status_Waiting"] = [
            "Waiting for a game. The overlay appears by itself when a game starts.",
            "Oyun bekleniyor. Oyun açılınca overlay kendiliğinden görünür.",
            "Warte auf ein Spiel. Das Overlay erscheint automatisch, sobald ein Spiel startet.",
            "Esperando un juego. El overlay aparece solo cuando se inicia un juego.",
            "En attente d'un jeu. L'overlay apparaît automatiquement au lancement d'un jeu.",
            "In attesa di un gioco. L'overlay appare da solo quando parte un gioco.",
            "Aguardando um jogo. O overlay aparece sozinho quando um jogo começa.",
            "Ожидание игры. Оверлей появится сам, когда игра запустится.",
            "等待游戏。游戏启动时叠加层会自动显示。",
            "ゲームを待機中。ゲームが起動するとオーバーレイが自動で表示されます。"],
        ["Status_InGame"] = [
            "In game: {0}, {1} FPS", "Oyunda: {0}, {1} FPS", "Im Spiel: {0}, {1} FPS", "En juego: {0}, {1} FPS",
            "En jeu : {0}, {1} FPS", "In gioco: {0}, {1} FPS", "Em jogo: {0}, {1} FPS", "В игре: {0}, {1} FPS",
            "游戏中：{0}，{1} FPS", "ゲーム中: {0}、{1} FPS"],
        ["Status_InGameNoFps"] = [
            "In game: {0}", "Oyunda: {0}", "Im Spiel: {0}", "En juego: {0}", "En jeu : {0}", "In gioco: {0}",
            "Em jogo: {0}", "В игре: {0}", "游戏中：{0}", "ゲーム中: {0}"],
        ["Status_Hidden"] = [
            "Overlay hidden. Press {0} to show it again.",
            "Overlay gizlendi. {0} ile geri açabilirsin.",
            "Overlay ausgeblendet. Mit {0} wieder einblenden.",
            "Overlay oculto. Pulsa {0} para mostrarlo de nuevo.",
            "Overlay masqué. Appuyez sur {0} pour le réafficher.",
            "Overlay nascosto. Premi {0} per mostrarlo di nuovo.",
            "Overlay oculto. Pressione {0} para mostrá-lo novamente.",
            "Оверлей скрыт. Нажмите {0}, чтобы показать снова.",
            "叠加层已隐藏。按 {0} 重新显示。",
            "オーバーレイを非表示にしました。{0} で再表示します。"],
        ["Status_Shown"] = [
            "Overlay is on screen.", "Overlay ekranda.", "Overlay wird angezeigt.", "El overlay está en pantalla.",
            "L'overlay est affiché.", "L'overlay è sullo schermo.", "O overlay está na tela.", "Оверлей на экране.",
            "叠加层正在显示。", "オーバーレイを表示中です。"],
        ["Status_Off"] = [
            "Overlay is turned off.", "Overlay kapalı.", "Overlay ist ausgeschaltet.", "El overlay está desactivado.",
            "L'overlay est désactivé.", "L'overlay è disattivato.", "O overlay está desativado.", "Оверлей отключён.",
            "叠加层已关闭。", "オーバーレイはオフです。"],
        ["Warn_PawnIo"] = [
            "CPU temperature can't be read: the PawnIO driver is needed.",
            "CPU sıcaklığı okunamıyor: bunun için PawnIO sürücüsü gerekli.",
            "CPU-Temperatur nicht lesbar: Der PawnIO-Treiber wird benötigt.",
            "No se puede leer la temperatura de la CPU: se necesita el controlador PawnIO.",
            "Impossible de lire la température du CPU : le pilote PawnIO est requis.",
            "Impossibile leggere la temperatura della CPU: serve il driver PawnIO.",
            "Não foi possível ler a temperatura da CPU: o driver PawnIO é necessário.",
            "Не удаётся прочитать температуру CPU: нужен драйвер PawnIO.",
            "无法读取 CPU 温度：需要 PawnIO 驱动。",
            "CPU 温度を読み取れません: PawnIO ドライバーが必要です。"],
        ["Warn_PawnIoOld"] = [
            "Your PawnIO version is old and doesn't work with FACEIT.",
            "PawnIO sürümün eski, FACEIT ile uyumsuz.",
            "Deine PawnIO-Version ist alt und nicht mit FACEIT kompatibel.",
            "Tu versión de PawnIO es antigua y no es compatible con FACEIT.",
            "Votre version de PawnIO est ancienne et incompatible avec FACEIT.",
            "La tua versione di PawnIO è vecchia e non è compatibile con FACEIT.",
            "Sua versão do PawnIO é antiga e não é compatível com o FACEIT.",
            "Ваша версия PawnIO устарела и несовместима с FACEIT.",
            "你的 PawnIO 版本较旧，与 FACEIT 不兼容。",
            "PawnIO のバージョンが古く、FACEIT と互換性がありません。"],
        ["Warn_FpsFailed"] = [
            "FPS measurement could not start: {0}", "FPS ölçümü başlatılamadı: {0}",
            "FPS-Messung konnte nicht starten: {0}", "No se pudo iniciar la medición de FPS: {0}",
            "Impossible de démarrer la mesure des FPS : {0}", "Impossibile avviare la misurazione degli FPS: {0}",
            "Não foi possível iniciar a medição de FPS: {0}", "Не удалось запустить измерение FPS: {0}",
            "无法启动 FPS 测量：{0}", "FPS の計測を開始できません: {0}"],
        ["Warn_Hotkey"] = [
            "{0} is used by another app; use Show / hide in the tray menu.",
            "{0} başka bir uygulama tarafından kullanılıyor; tepsi menüsündeki göster / gizle'yi kullan.",
            "{0} wird von einer anderen App verwendet; nutze Ein-/Ausblenden im Tray-Menü.",
            "Otra aplicación usa {0}; usa Mostrar / ocultar en el menú de la bandeja.",
            "{0} est utilisé par une autre application ; utilisez Afficher / masquer dans le menu de la zone de notification.",
            "{0} è usato da un'altra app; usa Mostra / nascondi nel menu dell'area di notifica.",
            "{0} está sendo usado por outro app; use Mostrar / ocultar no menu da bandeja.",
            "{0} занят другим приложением; используйте «Показать / скрыть» в меню трея.",
            "{0} 已被其他应用占用；请使用托盘菜单中的“显示 / 隐藏”。",
            "{0} は別のアプリが使用中です。トレイメニューの「表示 / 非表示」を使ってください。"],
        ["Btn_InstallPawnIo"] = [
            "Install PawnIO", "PawnIO'yu kur", "PawnIO installieren", "Instalar PawnIO", "Installer PawnIO",
            "Installa PawnIO", "Instalar PawnIO", "Установить PawnIO", "安装 PawnIO", "PawnIO をインストール"],
        ["Btn_UpdatePawnIo"] = [
            "Update PawnIO", "PawnIO'yu güncelle", "PawnIO aktualisieren", "Actualizar PawnIO", "Mettre à jour PawnIO",
            "Aggiorna PawnIO", "Atualizar PawnIO", "Обновить PawnIO", "更新 PawnIO", "PawnIO を更新"],
        ["Btn_Installing"] = [
            "Installing…", "Kuruluyor…", "Wird installiert…", "Instalando…", "Installation…", "Installazione…",
            "Instalando…", "Установка…", "正在安装…", "インストール中…"],
        ["Btn_Updating"] = [
            "Updating…", "Güncelleniyor…", "Wird aktualisiert…", "Actualizando…", "Mise à jour…", "Aggiornamento…",
            "Atualizando…", "Обновление…", "正在更新…", "更新中…"],
        ["Msg_PawnIoRestart"] = [
            "PawnIO was updated. It takes effect after a restart.",
            "PawnIO güncellendi. Yeniden başlatınca etkinleşir.",
            "PawnIO wurde aktualisiert. Wirksam nach einem Neustart.",
            "PawnIO se actualizó. Se aplicará al reiniciar.",
            "PawnIO a été mis à jour. Effectif après un redémarrage.",
            "PawnIO è stato aggiornato. Sarà attivo dopo il riavvio.",
            "O PawnIO foi atualizado. Entra em vigor após reiniciar.",
            "PawnIO обновлён. Изменения вступят в силу после перезагрузки.",
            "PawnIO 已更新。重启后生效。",
            "PawnIO を更新しました。再起動後に有効になります。"],
        ["Msg_PawnIoInstallRestart"] = [
            "PawnIO was installed. It takes effect after a restart.",
            "PawnIO kuruldu. Yeniden başlatınca etkinleşir.",
            "PawnIO wurde installiert. Wirksam nach einem Neustart.",
            "PawnIO se instaló. Se aplicará al reiniciar.",
            "PawnIO a été installé. Effectif après un redémarrage.",
            "PawnIO è stato installato. Sarà attivo dopo il riavvio.",
            "O PawnIO foi instalado. Entra em vigor após reiniciar.",
            "PawnIO установлен. Изменения вступят в силу после перезагрузки.",
            "PawnIO 已安装。重启后生效。",
            "PawnIO をインストールしました。再起動後に有効になります。"],
        ["Msg_PawnIoFailed"] = [
            "PawnIO could not be installed. Its download page is opening in your browser.",
            "PawnIO kurulamadı. Kurulum sayfası tarayıcıda açılıyor.",
            "PawnIO konnte nicht installiert werden. Die Download-Seite wird im Browser geöffnet.",
            "No se pudo instalar PawnIO. Se abrirá su página de descarga en el navegador.",
            "PawnIO n'a pas pu être installé. Sa page de téléchargement s'ouvre dans le navigateur.",
            "Impossibile installare PawnIO. La pagina di download si apre nel browser.",
            "Não foi possível instalar o PawnIO. A página de download será aberta no navegador.",
            "Не удалось установить PawnIO. Страница загрузки откроется в браузере.",
            "无法安装 PawnIO。将在浏览器中打开下载页面。",
            "PawnIO をインストールできませんでした。ダウンロードページをブラウザーで開きます。"],
        ["Msg_PawnIoUpdateFailed"] = [
            "PawnIO could not be updated. Its download page is opening in your browser.",
            "PawnIO güncellenemedi. Kurulum sayfası tarayıcıda açılıyor.",
            "PawnIO konnte nicht aktualisiert werden. Die Download-Seite wird im Browser geöffnet.",
            "No se pudo actualizar PawnIO. Se abrirá su página de descarga en el navegador.",
            "PawnIO n'a pas pu être mis à jour. Sa page de téléchargement s'ouvre dans le navigateur.",
            "Impossibile aggiornare PawnIO. La pagina di download si apre nel browser.",
            "Não foi possível atualizar o PawnIO. A página de download será aberta no navegador.",
            "Не удалось обновить PawnIO. Страница загрузки откроется в браузере.",
            "无法更新 PawnIO。将在浏览器中打开下载页面。",
            "PawnIO を更新できませんでした。ダウンロードページをブラウザーで開きます。"],
        ["Version"] = ["Version {0}", "Sürüm {0}", "Version {0}", "Versión {0}", "Version {0}", "Versione {0}", "Versão {0}", "Версия {0}", "版本 {0}", "バージョン {0}"],
        ["Opt_Background"] = ["Background", "Arka plan", "Hintergrund", "Fondo", "Arrière-plan", "Sfondo", "Fundo", "Фон", "背景", "背景"],
        ["Opt_Color"] = ["Text color", "Yazı rengi", "Textfarbe", "Color del texto", "Couleur du texte", "Colore del testo", "Cor do texto", "Цвет текста", "文字颜色", "文字色"],
        ["Color_colorful"] = ["Colorful", "Renkli", "Bunt", "Colorido", "Coloré", "Colorato", "Colorido", "Цветной", "彩色", "カラフル"],
        ["Color_white"] = ["White", "Beyaz", "Weiß", "Blanco", "Blanc", "Bianco", "Branco", "Белый", "白色", "白"],
        ["Color_yellow"] = ["Yellow", "Sarı", "Gelb", "Amarillo", "Jaune", "Giallo", "Amarelo", "Жёлтый", "黄色", "黄"],
        ["Color_green"] = ["Green", "Yeşil", "Grün", "Verde", "Vert", "Verde", "Verde", "Зелёный", "绿色", "緑"],
        ["Color_cyan"] = ["Cyan", "Camgöbeği", "Cyan", "Cian", "Cyan", "Ciano", "Ciano", "Голубой", "青色", "シアン"],
        ["Color_red"] = ["Red", "Kırmızı", "Rot", "Rojo", "Rouge", "Rosso", "Vermelho", "Красный", "红色", "赤"],
        ["Tray_Open"] = [
            "Open PeekFPS", "PeekFPS'i aç", "PeekFPS öffnen", "Abrir PeekFPS", "Ouvrir PeekFPS",
            "Apri PeekFPS", "Abrir PeekFPS", "Открыть PeekFPS", "打开 PeekFPS", "PeekFPS を開く"],
        ["Tray_Toggle"] = [
            "Show / hide overlay   ({0})", "Overlay'i göster / gizle   ({0})",
            "Overlay ein-/ausblenden   ({0})", "Mostrar / ocultar overlay   ({0})",
            "Afficher / masquer l'overlay   ({0})", "Mostra / nascondi overlay   ({0})",
            "Mostrar / ocultar overlay   ({0})", "Показать / скрыть оверлей   ({0})",
            "显示 / 隐藏叠加层   ({0})", "オーバーレイの表示 / 非表示   ({0})"],
        ["Tray_Exit"] = ["Exit", "Çıkış", "Beenden", "Salir", "Quitter", "Esci", "Sair", "Выход", "退出", "終了"],
        ["Pos_Title"] = [
            "Where on screen?", "Ekranda nerede dursun?", "Wo auf dem Bildschirm?", "¿En qué parte de la pantalla?",
            "Où à l'écran ?", "Dove sullo schermo?", "Onde na tela?", "Где на экране?", "显示在屏幕哪里？", "画面のどこに表示？"],
        ["Pos_Hint"] = [
            "Pick a corner, or press Drag to move and move the preview on the small screen.",
            "Hazır bir köşe seç ya da Sürükleyerek taşı'ya basıp küçük ekrandaki göstergeyi taşı.",
            "Wähle eine Ecke oder klicke auf Ziehen und verschiebe die Vorschau auf dem kleinen Bildschirm.",
            "Elige una esquina, o pulsa Arrastrar y mueve la vista previa en la pantalla pequeña.",
            "Choisissez un coin, ou cliquez sur Glisser et déplacez l'aperçu sur le petit écran.",
            "Scegli un angolo, oppure premi Trascina e sposta l'anteprima sul piccolo schermo.",
            "Escolha um canto, ou clique em Arrastar e mova a prévia na tela pequena.",
            "Выберите угол или нажмите «Перетащить» и двигайте превью на маленьком экране.",
            "选择一个角落，或点击“拖动”后在小屏幕上移动预览。",
            "角を選ぶか、「ドラッグで移動」を押して小さな画面のプレビューを動かします。"],
        ["Btn_Drag"] = [
            "Drag to move", "Sürükleyerek taşı", "Ziehen", "Arrastrar", "Glisser", "Trascina", "Arrastrar",
            "Перетащить", "拖动", "ドラッグで移動"],
        ["Tip_Drag"] = [
            "While on, drag the preview with the mouse; the overlay follows if it is showing.",
            "Açıkken küçük ekrandaki göstergeyi fareyle sürükleyebilirsin; overlay ekrandaysa o da birlikte kayar.",
            "Wenn aktiv, die Vorschau mit der Maus ziehen; das Overlay folgt, wenn es angezeigt wird.",
            "Mientras está activo, arrastra la vista previa con el ratón; el overlay la sigue si está visible.",
            "Activé, faites glisser l'aperçu à la souris ; l'overlay suit s'il est affiché.",
            "Quando è attivo, trascina l'anteprima con il mouse; l'overlay la segue se è visibile.",
            "Ativado, arraste a prévia com o mouse; o overlay acompanha se estiver visível.",
            "Когда включено, перетаскивайте превью мышью; оверлей следует за ним, если он показан.",
            "开启后可用鼠标拖动预览；叠加层显示时会同步移动。",
            "オンの間はマウスでプレビューをドラッグできます。オーバーレイ表示中は一緒に動きます。"],
        ["Pos_TL"] = ["Top left", "Sol üst", "Oben links", "Arriba izquierda", "En haut à gauche", "In alto a sinistra", "Superior esquerdo", "Слева сверху", "左上", "左上"],
        ["Pos_TC"] = ["Top center", "Üst orta", "Oben Mitte", "Arriba centro", "En haut au centre", "In alto al centro", "Superior central", "Сверху по центру", "顶部居中", "上中央"],
        ["Pos_TR"] = ["Top right", "Sağ üst", "Oben rechts", "Arriba derecha", "En haut à droite", "In alto a destra", "Superior direito", "Справа сверху", "右上", "右上"],
        ["Pos_BL"] = ["Bottom left", "Sol alt", "Unten links", "Abajo izquierda", "En bas à gauche", "In basso a sinistra", "Inferior esquerdo", "Слева снизу", "左下", "左下"],
        ["Pos_BR"] = ["Bottom right", "Sağ alt", "Unten rechts", "Abajo derecha", "En bas à droite", "In basso a destra", "Inferior direito", "Справа снизу", "右下", "右下"],
        ["Show_Title"] = [
            "When to show it?", "Ne zaman görünsün?", "Wann anzeigen?", "¿Cuándo mostrarlo?", "Quand l'afficher ?",
            "Quando mostrarlo?", "Quando mostrar?", "Когда показывать?", "何时显示？", "いつ表示する？"],
        ["Show_Game"] = ["While gaming", "Oyun açıkken", "Beim Spielen", "Al jugar", "En jeu", "Durante il gioco", "Ao jogar", "Во время игры", "游戏时", "ゲーム中"],
        ["Show_Always"] = ["Always", "Hep göster", "Immer", "Siempre", "Toujours", "Sempre", "Sempre", "Всегда", "始终", "常に"],
        ["Show_Never"] = ["Never", "Gösterme", "Nie", "Nunca", "Jamais", "Mai", "Nunca", "Никогда", "从不", "表示しない"],
        ["Opt_Autostart"] = [
            "Start in the background with Windows", "Windows açılınca arka planda başlat",
            "Mit Windows im Hintergrund starten", "Iniciar en segundo plano con Windows",
            "Démarrer en arrière-plan avec Windows", "Avvia in background con Windows",
            "Iniciar em segundo plano com o Windows", "Запускать в фоне вместе с Windows",
            "随 Windows 在后台启动", "Windows 起動時にバックグラウンドで開始"],
        ["Opt_Hotkey"] = [
            "Show / hide shortcut", "Göster / gizle kısayolu", "Kürzel ein-/ausblenden", "Atajo mostrar / ocultar",
            "Raccourci afficher / masquer", "Scorciatoia mostra / nascondi", "Atalho mostrar / ocultar",
            "Сочетание показать / скрыть", "显示 / 隐藏快捷键", "表示 / 非表示のショートカット"],
        ["Tip_Hotkey"] = [
            "Click, then press the new combination (with Ctrl, Alt, Shift or Win). Esc cancels.",
            "Tıkla, sonra yeni kombinasyona bas (Ctrl, Alt, Shift veya Win ile). Esc iptal eder.",
            "Klicken, dann die neue Kombination drücken (mit Strg, Alt, Umschalt oder Win). Esc bricht ab.",
            "Haz clic y pulsa la nueva combinación (con Ctrl, Alt, Shift o Win). Esc cancela.",
            "Cliquez, puis appuyez sur la nouvelle combinaison (avec Ctrl, Alt, Maj ou Win). Échap annule.",
            "Fai clic, poi premi la nuova combinazione (con Ctrl, Alt, Maiusc o Win). Esc annulla.",
            "Clique e pressione a nova combinação (com Ctrl, Alt, Shift ou Win). Esc cancela.",
            "Нажмите, затем новое сочетание (с Ctrl, Alt, Shift или Win). Esc — отмена.",
            "点击后按下新的组合键（含 Ctrl、Alt、Shift 或 Win）。Esc 取消。",
            "クリックして新しい組み合わせを押してください (Ctrl、Alt、Shift、Win のいずれかと)。Esc でキャンセル。"],
        ["FontSize"] = [
            "Text size", "Yazı boyutu", "Textgröße", "Tamaño del texto", "Taille du texte", "Dimensione del testo",
            "Tamanho do texto", "Размер текста", "文字大小", "文字サイズ"],
        ["Metrics_Title"] = [
            "What to show?", "Neler görünsün?", "Was anzeigen?", "¿Qué mostrar?", "Qu'afficher ?", "Cosa mostrare?",
            "O que mostrar?", "Что показывать?", "显示哪些内容？", "何を表示する？"],
        ["M_FrameTime"] = [
            "Frame time (ms)", "Kare süresi (ms)", "Frametime (ms)", "Tiempo de fotograma (ms)", "Temps d'image (ms)",
            "Tempo per frame (ms)", "Tempo de quadro (ms)", "Время кадра (мс)", "帧时间 (ms)", "フレームタイム (ms)"],
        ["M_OnePercentLow"] = ["1% low FPS", "%1 düşük FPS", "1%-Low-FPS", "FPS mínimos (1%)", "FPS 1 % bas", "FPS minimi (1%)",
            "FPS mínimos (1%)", "FPS 1% минимум", "1% 低帧", "1% Low FPS"],
        ["M_CpuLoad"] = ["CPU usage", "CPU kullanımı", "CPU-Auslastung", "Uso de CPU", "Utilisation CPU", "Utilizzo CPU", "Uso da CPU", "Загрузка CPU", "CPU 占用", "CPU 使用率"],
        ["M_CpuTemp"] = ["CPU temperature", "CPU sıcaklığı", "CPU-Temperatur", "Temperatura de CPU", "Température CPU", "Temperatura CPU", "Temperatura da CPU", "Температура CPU", "CPU 温度", "CPU 温度"],
        ["M_GpuLoad"] = ["GPU usage", "GPU kullanımı", "GPU-Auslastung", "Uso de GPU", "Utilisation GPU", "Utilizzo GPU", "Uso da GPU", "Загрузка GPU", "GPU 占用", "GPU 使用率"],
        ["M_GpuTemp"] = ["GPU temperature", "GPU sıcaklığı", "GPU-Temperatur", "Temperatura de GPU", "Température GPU", "Temperatura GPU", "Temperatura da GPU", "Температура GPU", "GPU 温度", "GPU 温度"],
        ["M_GpuPower"] = ["GPU power", "GPU gücü", "GPU-Leistung", "Potencia de GPU", "Puissance GPU", "Potenza GPU", "Potência da GPU", "Мощность GPU", "GPU 功耗", "GPU 消費電力"],
        ["M_Vram"] = [
            "Video memory (VRAM)", "Ekran kartı belleği (VRAM)", "Grafikspeicher (VRAM)", "Memoria de vídeo (VRAM)",
            "Mémoire vidéo (VRAM)", "Memoria video (VRAM)", "Memória de vídeo (VRAM)", "Видеопамять (VRAM)",
            "显存 (VRAM)", "ビデオメモリ (VRAM)"],
        ["Opt_WarningColors"] = [
            "Warning colors", "Uyarı renkleri", "Warnfarben", "Colores de aviso", "Couleurs d'alerte", "Colori di avviso",
            "Cores de alerta", "Цвета предупреждений", "警告颜色", "警告色"],
        ["Tip_WarningColors"] = [
            "GPU at 85 °C or more and CPU at 90 °C or more turn red; 1% low FPS under half the 30 s average FPS turns yellow.",
            "GPU 85 °C ve üstü, CPU 90 °C ve üstü kırmızı; %1 düşük FPS, son 30 sn ortalama FPS'in yarısının altındaysa sarı.",
            "GPU ab 85 °C und CPU ab 90 °C werden rot; 1%-Low-FPS unter der Hälfte der durchschnittlichen FPS (30 s) werden gelb.",
            "GPU desde 85 °C y CPU desde 90 °C en rojo; FPS mínimos (1%) por debajo de la mitad de los FPS medios (30 s) en amarillo.",
            "GPU à partir de 85 °C et CPU à partir de 90 °C en rouge ; FPS 1 % bas sous la moitié des FPS moyens (30 s) en jaune.",
            "GPU da 85 °C e CPU da 90 °C in rosso; FPS minimi (1%) sotto la metà degli FPS medi (30 s) in giallo.",
            "GPU a partir de 85 °C e CPU a partir de 90 °C em vermelho; FPS mínimos (1%) abaixo da metade dos FPS médios (30 s) em amarelo.",
            "GPU от 85 °C и CPU от 90 °C — красным; FPS 1% минимум ниже половины среднего FPS (30 с) — жёлтым.",
            "GPU ≥ 85 °C、CPU ≥ 90 °C 显示为红色；1% 低帧低于 30 秒平均 FPS 一半时显示为黄色。",
            "GPU 85 °C 以上、CPU 90 °C 以上は赤、1% Low FPS が 30 秒平均 FPS の半分未満なら黄色。"],
        ["Mode_Title"] = ["Mode", "Mod", "Modus", "Modo", "Mode", "Modalità", "Modo", "Режим", "模式", "モード"],
        ["Mode_Standard"] = ["Standard", "Standart", "Standard", "Estándar", "Standard", "Standard", "Padrão", "Обычный", "标准", "標準"],
        ["Mode_Advanced"] = ["Advanced", "Gelişmiş", "Erweitert", "Avanzado", "Avancé", "Avanzata", "Avançado", "Расширенный", "高级", "詳細"],
        ["Mode_AdvHint"] = [
            "Add any CPU, GPU or RAM sensor: temperature, MHz, watts, load.",
            "CPU, GPU ve RAM'den sıcaklık, MHz, Watt, yük gibi her sensörü ekleyebilirsin.",
            "Beliebige CPU-, GPU- oder RAM-Sensoren: Temperatur, MHz, Watt, Last.",
            "Añade cualquier sensor de CPU, GPU o RAM: temperatura, MHz, vatios, carga.",
            "Ajoutez tout capteur CPU, GPU ou RAM : température, MHz, watts, charge.",
            "Aggiungi qualsiasi sensore di CPU, GPU o RAM: temperatura, MHz, watt, carico.",
            "Adicione qualquer sensor de CPU, GPU ou RAM: temperatura, MHz, watts, carga.",
            "Любой датчик CPU, GPU или RAM: температура, МГц, ватты, нагрузка.",
            "可添加任意 CPU、GPU 或内存传感器：温度、MHz、功耗、负载。",
            "CPU・GPU・RAM の任意のセンサーを追加: 温度、MHz、ワット、負荷。"],
        ["Language"] = ["Language", "Dil", "Sprache", "Idioma", "Langue", "Lingua", "Idioma", "Язык", "语言", "言語"],
        ["Err_Title"] = [
            "PeekFPS error", "PeekFPS hatası", "PeekFPS-Fehler", "Error de PeekFPS", "Erreur PeekFPS",
            "Errore di PeekFPS", "Erro do PeekFPS", "Ошибка PeekFPS", "PeekFPS 错误", "PeekFPS エラー"],
        ["Err_Saved"] = [
            "Details were saved to:", "Ayrıntılar kaydedildi:", "Details gespeichert in:", "Detalles guardados en:",
            "Détails enregistrés dans :", "Dettagli salvati in:", "Detalhes salvos em:", "Подробности сохранены в:",
            "详细信息已保存到：", "詳細の保存先:"],
        ["Err_Autostart"] = [
            "The startup task could not be created.", "Zamanlanmış görev oluşturulamadı.",
            "Die Autostart-Aufgabe konnte nicht erstellt werden.", "No se pudo crear la tarea de inicio.",
            "Impossible de créer la tâche de démarrage.", "Impossibile creare l'attività di avvio.",
            "Não foi possível criar a tarefa de inicialização.", "Не удалось создать задачу автозапуска.",
            "无法创建开机启动任务。", "スタートアップタスクを作成できませんでした。"],
        ["Sens_Panel"] = ["Sensors", "Sensörler", "Sensoren", "Sensores", "Capteurs", "Sensori", "Sensores", "Датчики", "传感器", "センサー"],
        ["Sens_Help"] = [
            "Ticked sensors appear on the overlay below the standard lines right away.",
            "İşaretlediğin sensörler overlay'de standart satırların altında hemen görünür.",
            "Markierte Sensoren erscheinen sofort im Overlay unter den Standardzeilen.",
            "Los sensores marcados aparecen al instante en el overlay, debajo de las líneas estándar.",
            "Les capteurs cochés s'affichent aussitôt dans l'overlay, sous les lignes standard.",
            "I sensori selezionati compaiono subito nell'overlay sotto le righe standard.",
            "Os sensores marcados aparecem na hora no overlay, abaixo das linhas padrão.",
            "Отмеченные датчики сразу появятся в оверлее под стандартными строками.",
            "勾选的传感器会立即显示在叠加层标准行下方。",
            "チェックしたセンサーはすぐに標準の行の下に表示されます。"],
        ["Kind_Temp"] = ["Temperature", "Sıcaklık", "Temperatur", "Temperatura", "Température", "Temperatura", "Temperatura", "Температура", "温度", "温度"],
        ["Kind_Power"] = ["Power", "Güç", "Leistung", "Potencia", "Puissance", "Potenza", "Potência", "Мощность", "功耗", "電力"],
        ["Kind_Clock"] = ["Clock", "Saat", "Takt", "Frecuencia", "Fréquence", "Frequenza", "Frequência", "Частота", "频率", "クロック"],
        ["Kind_Load"] = ["Load", "Yük", "Last", "Carga", "Charge", "Carico", "Carga", "Нагрузка", "负载", "負荷"],
        ["Kind_Memory"] = ["Memory", "Bellek", "Speicher", "Memoria", "Mémoire", "Memoria", "Memória", "Память", "内存", "メモリ"],
        ["Kind_Other"] = ["Other", "Diğer", "Sonstige", "Otros", "Autres", "Altro", "Outros", "Прочее", "其他", "その他"],
        ["Sens_Search"] = ["_Search:", "_Ara:", "_Suchen:", "_Buscar:", "_Rechercher :", "_Cerca:", "_Pesquisar:", "_Поиск:", "搜索(_S)：", "検索(_S):"],
    };
}
