namespace CoaiMcp.Core.GateVariants;

/// <summary>
/// The words coai itself writes on a gate page, in the five languages of <see cref="GateLanguages"/> (issue #1248). A label is one
/// row with all five, so none can miss a language. They are text of the page, never of a script: the kit's scripts, and so the
/// hashes the CSP allows, are the same in every language.
/// </summary>
public sealed class GateLabels
{
    private readonly string _language;

    private GateLabels(string language) => _language = GateLanguages.Of(language);

    /// <summary>The labels in <paramref name="language"/>; an unknown one is English.</summary>
    public static GateLabels In(string language) => new(language);

    /// <summary>The page's <c>lang</c>.</summary>
    public string Language => _language;

    public string Today => Say("Today", "Сейчас", "Зараз", "Heute", "Hoy");
    public string Variant => Say("Variant", "Вариант", "Варіант", "Variante", "Variante");
    public string Variants => Say("Variants", "Варианты", "Варіанти", "Varianten", "Variantes");
    public string Compare => Say("Compare", "Сравнить", "Порівняти", "Vergleich", "Comparar");
    public string All => Say("All", "Все", "Усі", "Alle", "Todas");
    public string AllTip => Say("All drawings side by side", "Все рисунки рядом", "Усі малюнки поруч", "Alle Zeichnungen nebeneinander", "Todos los dibujos, uno al lado del otro");
    public string View => Say("View", "Вид", "Вигляд", "Ansicht", "Vista");
    public string Screen => Say("Screen", "Экран", "Екран", "Bildschirm", "Pantalla");
    public string Mouse => Say("Mouse", "Мышь", "Миша", "Maus", "Ratón");
    public string Interact => Say("Interact", "Нажимать", "Натискати", "Bedienen", "Usar");
    public string Move => Say("Move", "Двигать", "Рухати", "Bewegen", "Mover");
    public string MoveTip => Say("Move and zoom with the mouse", "Двигать и менять масштаб мышью", "Рухати й змінювати масштаб мишею", "Mit der Maus bewegen und zoomen", "Mover y ampliar con el ratón");
    public string Marks => Say("Marks", "Метки", "Мітки", "Marken", "Marcas");
    public string MarksTip => Say("Show change marks", "Показывать метки изменений", "Показувати мітки змін", "Änderungen markieren", "Mostrar las marcas de cambios");
    public string Added => Say("added", "новое", "нове", "neu", "nuevo");
    public string Changed => Say("changed", "изменено", "змінено", "geändert", "cambiado");
    public string Removed => Say("removed", "убрано", "прибрано", "entfernt", "quitado");
    public string ZoomIn => Say("Zoom in", "Увеличить", "Збільшити", "Vergrößern", "Ampliar");
    public string ZoomOut => Say("Zoom out", "Уменьшить", "Зменшити", "Verkleinern", "Reducir");
    public string ZoomReset => Say("Back to 100%", "Вернуть 100%", "Повернути 100%", "Zurück auf 100 %", "Volver al 100 %");
    public string Fit => Say("Fit", "Вписать", "Вписати", "Einpassen", "Ajustar");
    public string Texts => Say("Texts", "Тексты", "Тексти", "Texte", "Textos");
    public string TextsTip => Say("Press the width that is on to hide the texts", "Нажмите включённую ширину ещё раз, чтобы скрыть тексты", "Натисніть увімкнену ширину ще раз, щоб сховати тексти", "Die aktive Breite noch einmal drücken blendet die Texte aus", "Pulse otra vez el ancho activo para ocultar los textos");
    public string Narrow => Say("Narrow", "Узкие", "Вузькі", "Schmal", "Estrechos");
    public string Wide => Say("Wide", "Широкие", "Широкі", "Breit", "Anchos");
    public string Hidden => Say("Hidden", "Скрыты", "Сховані", "Ausgeblendet", "Ocultos");
    public string PageSettings => Say("Settings of the gate page", "Настройки страницы гейта", "Налаштування сторінки гейта", "Einstellungen der Gate-Seite", "Ajustes de la página");
    public string TextsAtOpening => Say("Texts when a gate opens", "Тексты при открытии гейта", "Тексти під час відкриття гейта", "Texte beim Öffnen eines Gates", "Textos al abrir un control");
    public string ScreensAs => Say("Screens of a drawing", "Экраны рисунка", "Екрани малюнка", "Bildschirme einer Zeichnung", "Pantallas de un dibujo");
    public string AsList => Say("A list", "Список", "Список", "Eine Liste", "Una lista");
    public string AsButtons => Say("Buttons in a row of their own", "Кнопки в отдельной строке", "Кнопки в окремому рядку", "Knöpfe in einer eigenen Zeile", "Botones en una fila propia");
    public string KeptNote => Say("Kept for every gate you open later.", "Запомнится для всех гейтов, которые вы откроете позже.", "Запам'ятається для всіх гейтів, які ви відкриєте пізніше.", "Gilt für jedes Gate, das Sie später öffnen.", "Se guarda para cada puerta que abra después.");
    public string FullScreen => Say("Full screen", "Во весь экран", "На весь екран", "Vollbild", "Pantalla completa");
    public string DesignGate => Say("Design gate", "Гейт дизайна", "Гейт дизайну", "Design-Gate", "Control de diseño");
    public string ArchitectureGate => Say("Architecture gate", "Гейт архитектуры", "Гейт архітектури", "Architektur-Gate", "Control de arquitectura");
    public string Problem => Say("The problem", "Проблема", "Проблема", "Das Problem", "El problema");
    public string WhatChanges => Say("What changes", "Что меняется", "Що змінюється", "Was sich ändert", "Qué cambia");
    public string How => Say("How", "Как", "Як", "Wie", "Cómo");
    public string Affects => Say("What it affects", "На что влияет", "На що впливає", "Was es betrifft", "A qué afecta");
    public string Comparison => Say("Comparison", "Сравнение", "Порівняння", "Vergleich", "Comparación");
    public string Difference => Say("Difference", "Разница", "Різниця", "Unterschied", "Diferencia");
    public string Better => Say("Better", "Лучше", "Краще", "Besser", "Mejor");
    public string Worse => Say("Worse", "Хуже", "Гірше", "Schlechter", "Peor");
    public string TradeOffs => Say("Trade-offs", "Чем жертвуем", "Чим жертвуємо", "Abwägung", "Compromisos");
    public string Why => Say("Why", "Почему", "Чому", "Warum", "Por qué");
    public string Recommended => Say("Recommended", "Рекомендуем", "Радимо", "Empfohlen", "Recomendada");
    public string Review => Say("Review", "Проверка", "Перевірка", "Prüfung", "Revisión");
    public string Effort => Say("Effort", "Работа", "Робота", "Aufwand", "Esfuerzo");
    public string Risk => Say("Risk", "Риск", "Ризик", "Risiko", "Riesgo");

    public string NoToday => Say(
        "This does not exist yet, so there is no Today.",
        "Этого ещё нет, поэтому нет вида «Сейчас».",
        "Цього ще немає, тому немає вигляду «Зараз».",
        "Das gibt es noch nicht, darum fehlt „Heute“.",
        "Esto aún no existe, por eso no hay «Hoy».");

    public string DesignHint => Say(
        "The mockups are drawn by an AI from markup; nobody rendered them for the reviewers. Data in them is made up.",
        "Макеты нарисовал ИИ из разметки; проверяющие видели только разметку. Данные в них выдуманы.",
        "Макети намалював ШІ з розмітки; рецензенти бачили лише розмітку. Дані в них вигадані.",
        "Die Entwürfe hat eine KI aus Markup gezeichnet; die Prüfer sahen nur das Markup. Die Daten darin sind erfunden.",
        "Las maquetas las dibujó una IA a partir de código; los revisores solo vieron el código. Sus datos son inventados.");

    public string DiagramHint => Say(
        "Hover over a block or an arrow, or move to it with Tab, to read what it is.",
        "Наведите мышь на блок или стрелку либо перейдите к ним клавишей Tab, чтобы прочитать, что это.",
        "Наведіть мишу на блок чи стрілку або перейдіть до них клавішею Tab, щоб прочитати, що це.",
        "Zeigen Sie auf einen Block oder Pfeil oder gehen Sie mit Tab dorthin, um zu lesen, was er ist.",
        "Señale un bloque o una flecha, o llegue con Tab, para leer qué es.");

    public string WhereToChoose => Say(
        "The choice is made in the coai panel in VS Code.",
        "Выбор делают в панели coai в VS Code.",
        "Вибір роблять у панелі coai у VS Code.",
        "Gewählt wird im coai-Panel in VS Code.",
        "La elección se hace en el panel de coai en VS Code.");

    /// <summary>The review of the file in one sentence.</summary>
    public string Reviewed(string verdict, int gating) => Say(
        $"Result: {verdict}. Important findings: {gating}.",
        $"Итог: {verdict}. Важных замечаний: {gating}.",
        $"Підсумок: {verdict}. Важливих зауважень: {gating}.",
        $"Ergebnis: {verdict}. Wichtige Befunde: {gating}.",
        $"Resultado: {verdict}. Hallazgos importantes: {gating}.");

    /// <summary>A variants file says its effort and risk in fixed English words; any other word is shown as it is.</summary>
    public string Size(string word) => word switch
    {
        "small" => Say("small", "мало", "мало", "klein", "pequeño"),
        "medium" => Say("medium", "средне", "середньо", "mittel", "medio"),
        "large" => Say("large", "много", "багато", "groß", "grande"),
        "low" => Say("low", "низкий", "низький", "niedrig", "bajo"),
        "high" => Say("high", "высокий", "високий", "hoch", "alto"),
        _ => word,
    };

    /// <summary>The risk word: "medium" is another word for a risk than for an amount of work in some languages.</summary>
    public string RiskWord(string word) => word == "medium" ? Say("medium", "средний", "середній", "mittel", "medio") : Size(word);

    private string Say(string en, string ru, string uk, string de, string es) => _language switch
    {
        "ru" => ru,
        "uk" => uk,
        "de" => de,
        "es" => es,
        _ => en,
    };
}
