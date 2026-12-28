using System.Globalization;
namespace Orbit;

internal static class L
{
    internal static bool Russian { get; private set; }
    internal static CultureInfo Culture => CultureInfo.GetCultureInfo(Russian ? "ru-RU" : "en-US");
    static readonly string FolderPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OrbitImageRing");
    internal static string Preference => Path.Combine(FolderPath, "language");

    internal static void Load(string path)
    {
        try { Russian = File.Exists(path) && File.ReadAllText(path).Trim() == "ru"; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Russian = false; }
    }

    internal static void Save(bool russian, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, russian ? "ru" : "en");
        Russian = russian;
    }

    internal static string TargetFailed(int percent) => Russian
        ? $"Не удалось уменьшить файл на {percent}% без изменения разрешения. Выбери «Своё» или уменьши размер изображения."
        : $"Couldn’t reduce the file by {percent}% at this resolution. Choose Custom or resize the image.";

    internal static string JpegQuality => Russian ? "Качество JPEG" : "JPEG quality";
    internal static string Quality => Russian ? "Качество" : "Quality";
    internal static string JpegError => Russian ? "Ошибка JPEG" : "JPEG error";
    internal static string OpenJpegFailed => Russian ? "Не удалось открыть JPEG." : "Couldn’t open the JPEG.";
    internal static string Original => Russian ? "Оригинал" : "Original";
    internal static string HoldOriginal => Russian ? "Удерживай кнопку или пробел" : "Hold this button or the space bar";
    internal static string ActualSize => Russian ? "Исходный масштаб" : "Actual size";
    internal static string MissingModel => Russian ? "Не найдена модель IS-Net." : "IS-Net model not found.";
    internal static string NoSubject => Russian ? "Не удалось отделить объект от фона. Попробуй фото с более чётким контуром." : "Couldn’t separate the subject from the background. Try a photo with clearer edges.";
    internal static string Brush => Russian ? "Кисть" : "Brush";
    internal static string Marker => Russian ? "Маркер" : "Highlighter";
    internal static string Line => Russian ? "Линия" : "Line";
    internal static string Arrow => Russian ? "Стрелка" : "Arrow";
    internal static string Rectangle => Russian ? "Прямоугольник" : "Rectangle";
    internal static string Oval => Russian ? "Овал" : "Oval";
    internal static string Blur => Russian ? "Размытие" : "Blur";
    internal static string Eraser => Russian ? "Ластик" : "Eraser";
    internal static string Thickness => Russian ? "Толщина" : "Thickness";
    internal static string Undo => Russian ? "Отменить" : "Undo";
    internal static string Redo => Russian ? "Повторить  Ctrl+Y" : "Redo  Ctrl+Y";
    internal static string Close => Russian ? "Закрыть" : "Close";
    internal static string SaveCopy => Russian ? "Сохранить копию" : "Save a copy";
    internal static string Format => Russian ? "Формат" : "Format";
    internal static string JpegCompression => Russian ? "Сжатие JPEG" : "JPEG compression";
    internal static string Resize => Russian ? "Размер" : "Resize";
    internal static string Crop => Russian ? "Обрезка" : "Crop";
    internal static string Draw => Russian ? "Рисунок" : "Draw";
    internal static string Redact => Russian ? "Скрыть фрагменты" : "Redact";
    internal static string BackgroundColor => Russian ? "Цвет фона" : "Background color";
    internal static string InvalidWidth => Russian ? "Проверь ширину" : "Check width";
    internal static string Width => Russian ? "Ширина" : "Width";
    internal static string Square => Russian ? "Квадрат" : "Square";
    internal static string Reset => Russian ? "Сбросить" : "Reset";
    internal static string Other => Russian ? "Другой" : "Custom";
    internal static string CompressionFailed => Russian ? "Сжатие не уменьшило размер." : "Compression didn’t reduce the file size.";
    internal static string Photo => Russian ? "Фото" : "Photo";
    internal static string TooLarge => Russian ? "Предел — 64 Мп и 32 768 пикселей по стороне." : "Images can be up to 64 MP and 32,768 pixels per side.";
    internal static string ReadFailed => Russian ? "Не удалось прочитать изображение. Для HEIC и AVIF может потребоваться кодек Windows." : "Couldn’t read this image. HEIC and AVIF may require a Windows codec.";
    internal static string Animation => Russian ? "Анимация пока не поддерживается." : "Animated images aren’t supported yet.";
    internal static string Incomplete => Russian ? "Не удалось прочитать файл целиком." : "Couldn’t read the entire file.";
    internal static string NameUnavailable => Russian ? "Не удалось подобрать свободное имя." : "Couldn’t find an available file name.";
    internal static string EncodingFailed => Russian ? "Ошибка кодирования изображения." : "Couldn’t encode the image.";
    internal static string TooTall => Russian ? "Слишком большая высота." : "Image height exceeds the limit.";
    internal static string Memory => Russian ? "Недостаточно памяти." : "Not enough memory.";
    internal static string StartupFailed => Russian ? "Не удалось изменить автозапуск" : "Couldn’t change the startup setting";
    internal static string Choose => Russian ? "Выбрать файл…" : "Choose file…";
    internal static string Glass => Russian ? "Стеклянное кольцо" : "Glass ring";
    internal static string Startup => Russian ? "Запускать при входе в Windows" : "Start with Windows";
    internal static string Help => Russian ? "Как вызвать кольцо" : "How to open the ring";
    internal static string Gesture => Russian ? "Перетащи файл и нажми левый Alt" : "Drag a file and press Left Alt";
    internal static string Drop => Russian ? "Отпусти кнопку мыши на нужном действии" : "Release the mouse button over an action.";
    internal static string Exit => Russian ? "Выйти" : "Exit";
    internal static string ChooseTitle => Russian ? "Orbit  ·  Выбери файл" : "Orbit  ·  Choose a file";
    internal static string Copied => Russian ? "Путь скопирован" : "Path copied";
    internal static string CopySaved => Russian ? "Копия сохранена" : "Copy saved";
    internal static string Compressing => Russian ? "Сжатие…" : "Compressing…";
    internal static string NoSavings => Russian ? "Файл не уменьшился" : "File size didn’t decrease";
    internal static string NoCopy => Russian ? "Копия не создана." : "No copy was saved.";
    internal static string Removing => Russian ? "Удаление фона…" : "Removing background…";
    internal static string Saved => Russian ? "Сохранено" : "Saved";
    internal static string ProcessingFailed => Russian ? "Не удалось обработать файл" : "Couldn’t process the file";
    internal static string Reveal => Russian ? "Показать в Проводнике" : "Show in File Explorer";
    internal static string JpegEncodingFailed => Russian ? "Ошибка кодирования JPEG." : "Couldn’t encode the JPEG.";
    internal static string SvgMemory => Russian ? "Недостаточно памяти для SVG." : "Not enough memory to create the SVG.";
    internal static string Compress => Russian ? "Сжать" : "Compress";
    internal static string Background => Russian ? "Фон" : "Background";
    internal static string FileLabel => Russian ? "Файл" : "File";
    internal static string Hide => Russian ? "Скрыть" : "Redact";
    internal static string More => Russian ? "Ещё" : "More";
    internal static string Custom => Russian ? "Своё" : "Custom";
    internal static string White => Russian ? "Белый" : "White";
    internal static string Black => Russian ? "Чёрный" : "Black";
    internal static string Color => Russian ? "Цвет" : "Color";
    internal static string Remove => Russian ? "Убрать" : "Remove";
    internal static string PathLabel => Russian ? "Путь" : "Path";
    internal static string Copy => Russian ? "Копия" : "Copy";
    internal static string Folder => Russian ? "Папка" : "Folder";
    internal static string Flip => Russian ? "Отразить" : "Flip";
    internal static string RemoveBackground => Russian ? "Убрать фон" : "Remove background";
    internal static string Language => Russian ? "Язык" : "Language";
    internal static string LanguageFailed => Russian ? "Не удалось сохранить язык" : "Couldn’t save language preference";
    internal static string AllFiles => Russian ? "Все файлы" : "All files";
    internal static string Documents => Russian ? "Документы" : "Documents";
    internal static string Sign => Russian ? "Подписать" : "Sign";
    internal static string SignPdf => Russian ? "Подписать PDF" : "Sign PDF";
    internal static string DrawSignature => Russian ? "Нарисовать" : "Draw";
    internal static string LoadSignature => Russian ? "Из файла" : "Import image";
    internal static string RepeatSignature => Russian ? "Повторить" : "Use again";
    internal static string Signature => Russian ? "Подпись" : "Signature";
    internal static string Insert => Russian ? "Вставить" : "Insert";
    internal static string ClearInk => Russian ? "Очистить" : "Clear";
    internal static string DeleteInk => Russian ? "Удалить" : "Delete";
    internal static string ZoomIn => Russian ? "Приблизить" : "Zoom in";
    internal static string ZoomOut => Russian ? "Отдалить" : "Zoom out";
    internal static string Page => Russian ? "Страница" : "Page";
    internal static string PrevPage => Russian ? "Предыдущая страница" : "Previous page";
    internal static string NextPage => Russian ? "Следующая страница" : "Next page";
    internal static string BlankInk => Russian ? "На изображении нет подписи." : "No signature found in this image.";
    internal static string PdfLocked => Russian ? "PDF защищён или уже подписан сертификатом. Выбери исходный документ." : "This PDF is protected or digitally signed. Choose the original document.";
    internal static string PdfError => Russian ? "Не удалось открыть PDF. Проверь файл и защиту паролем." : "Couldn’t open this PDF. Check the file and its password protection.";
    internal static string Duplicate => Russian ? "Дубликат" : "Duplicate";
    internal static string ToClipboard => Russian ? "В буфер" : "Copy file";
    internal static string FileCopied => Russian ? "Файл скопирован" : "File copied";
    internal static string Archiving => Russian ? "Создаю ZIP…" : "Creating ZIP…";
    internal static string Copying => Russian ? "Копирую файл…" : "Copying file…";
    internal static string Converting(string ext) => Russian ? $"Сохраняю в {ext}…" : $"Converting to {ext}…";
    internal static string WordMissing => Russian ? "Для конвертации нужен Microsoft Word для Windows." : "Document conversion requires Microsoft Word for Windows.";
    internal static string WordBusy => Russian ? "Не удалось запустить отдельный экземпляр Word." : "Couldn’t start a separate Word instance.";
    internal static string WordTimeout => Russian ? "Word не завершил конвертацию за 2 минуты." : "Word didn’t finish converting within two minutes.";
    internal static string WordFailed => Russian ? "Word не смог преобразовать документ. Проверь, открывается ли он без пароля." : "Word couldn’t convert the document. Check that it opens without a password.";
    internal static string ImageFilter => Russian ? "Изображения" : "Images";
    internal static string Megabytes => Russian ? "МБ" : "MB";
    internal static string Kilobytes => Russian ? "КБ" : "KB";
    internal static string Bytes => Russian ? "Б" : "B";
    internal static string Pixels => Russian ? "пикс." : "px";
    internal static string MissingRuntime => Russian ? "Установи Microsoft Visual C++ Redistributable (x64) и перезапусти Orbit." : "Install the Microsoft Visual C++ Redistributable (x64), then restart Orbit.";
}
