using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

/// <summary>Validates a complete candidate before the running campaign can adopt it.</summary>
public static class CampaignConfiguration
{
    public static bool TryParse(string json, out DemoContent content, out string error)
    {
        content = null;
        try
        {
            DemoContent candidate = JsonUtility.FromJson<DemoContent>(json);
            NormalizeOptionalArrays(candidate);
            Validate(candidate);
            content = candidate;
            error = null;
            return true;
        }
        catch (Exception exception)
        {
            error = exception.Message;
            return false;
        }
    }

    // Unity may deserialize omitted array fields as null or empty arrays.
    // Both forms use the same defaults before the candidate is validated.
    private static void NormalizeOptionalArrays(DemoContent content)
    {
        if (content == null) return;
        if (content.puzzles == null) content.puzzles = Array.Empty<DemoPuzzle>();
        foreach (var order in content.orders ?? Array.Empty<DemoOrder>())
        {
            if (order == null) continue;
            if (order.questions == null) order.questions = Array.Empty<DemoQuestion>();
            if (order.followupQuestions == null) order.followupQuestions = Array.Empty<DemoQuestion>();
            if (order.branches == null) order.branches = Array.Empty<DemoBranch>();
            if (order.papers == null) order.papers = Array.Empty<string>();
        }
    }

    private static void Require(bool condition, string path, string message)
    {
        if (!condition) throw new FormatException(path + " — " + message);
    }

    private static HashSet<string> Ids(IEnumerable<string> ids, string path)
    {
        Require(ids != null, path, "ожидается массив");
        var set = new HashSet<string>(StringComparer.Ordinal);
        int index = 0;
        foreach (string id in ids)
        {
            Require(!string.IsNullOrWhiteSpace(id), path + "[" + index + "].id", "пустой идентификатор");
            Require(set.Add(id), path + "[" + index + "].id", "повторяется " + id);
            index++;
        }
        return set;
    }

    private static void Reference(HashSet<string> ids, string id, string path)
    {
        if (string.IsNullOrEmpty(id)) return;
        Require(ids.Contains(id), path, "не найден " + id);
    }

    public static void Validate(DemoContent content)
    {
        Require(content != null, "$", "ожидается объект кампании");
        Require(content.documents != null && content.documents.All(x => x != null), "documents", "ожидаются определения бумаг");
        Require(content.orders != null && content.orders.Length > 0 && content.orders.All(x => x != null), "orders", "ожидается хотя бы один заказ");
        Require(content.puzzles != null && content.puzzles.All(x => x != null), "puzzles", "ожидается массив");
        Require(content.flow != null && content.flow.Length > 0, "flow", "ожидается непустая очередь");
        Require(content.tutorial != null && content.ending != null && content.imp != null && content.wife != null,
            "$", "отсутствуют tutorial, ending, imp или wife");

        var documents = Ids(content.documents.Select(x => x.id), "documents");
        var orders = Ids(content.orders.Select(x => x.id), "orders");
        var puzzles = Ids(content.puzzles.Select(x => x.id), "puzzles");
        var flags = new HashSet<string>(documents);
        flags.UnionWith(puzzles.Select(x => x + "_complete"));
        flags.UnionWith(new[] { "duck_verified", "burial_verified", "letter_verified", "lantern_place_selected" });

        for (int i = 0; i < content.documents.Length; i++)
        {
            var doc = content.documents[i];
            Require(doc.storage == "board" || doc.storage == "archive", "documents[" + i + "].storage", "ожидается board или archive");
            CheckRect(doc.inkRect, "documents[" + i + "].inkRect");
            CheckRect(doc.uvRect, "documents[" + i + "].uvRect");
            CheckRect(doc.backUvRect, "documents[" + i + "].backUvRect");
            foreach(var secret in doc.secrets ?? Array.Empty<DemoUvSecret>())
            {
                Require(secret != null && !string.IsNullOrEmpty(secret.flag), "documents.secrets", "отсутствует флаг чернил");
                Require(secret.rect != null && secret.rect.Length == 4, "documents.secrets.rect", "отсутствует область чернил");
                CheckRect(secret.rect, "documents.secrets.rect");
            }
        }
        for (int i = 0; i < content.orders.Length; i++)
        {
            var order = content.orders[i];
            string path = "orders[" + i + "]";
            Require(!string.IsNullOrWhiteSpace(order.speaker) && !string.IsNullOrWhiteSpace(order.npc),
                path, "отсутствует speaker или npc");
            Require(order.intro != null && order.intro.All(x => x != null), path + ".intro", "ожидается массив реплик");
            Require(order.options != null && order.options.Length > 0 && order.options.All(x => x != null),
                path + ".options", "ожидается хотя бы один ответ");
            var options = Ids(order.options.Select(x => x.id), path + ".options");
            Reference(documents, order.resultPaper, path + ".resultPaper");
            Reference(flags, order.verification, path + ".verification");
            foreach (string id in order.papers ?? Array.Empty<string>()) Reference(documents, id, path + ".papers");
            for (int j = 0; j < order.options.Length; j++)
            {
                var option = order.options[j];
                Require(!string.IsNullOrWhiteSpace(option.text) && !string.IsNullOrWhiteSpace(option.label),
                    path + ".options[" + j + "]", "отсутствует text или label");
                Reference(documents, option.document, path + ".options[" + j + "].document");
                Reference(flags, option.requires, path + ".options[" + j + "].requires");
            }
            var allQuestions=order.questions.Concat(order.followupQuestions??Array.Empty<DemoQuestion>()).ToArray();
            Require(allQuestions.All(q=>q!=null),path+".questions","пустой вопрос");
            var questionIds=Ids(allQuestions.Select(q=>q.id),path+".questions");
            foreach (var question in allQuestions)
            {
                Require(question != null, path + ".questions", "пустой вопрос");
                Reference(documents, question.inspect, path + ".questions.inspect");
                Reference(documents, question.document, path + ".questions.document");
                Reference(puzzles, question.action, path + ".questions.action");
                Reference(flags, question.requires, path + ".questions.requires");
                foreach(var followup in question.followups??Array.Empty<string>())Reference(questionIds,followup,path+".questions.followups");
            }
            foreach (var branch in order.branches ?? Array.Empty<DemoBranch>())
            {
                Require(branch != null && branch.options != null && branch.options.Length > 0, path + ".branches", "нет уточнений");
                foreach (string id in branch.options) Reference(options, id, path + ".branches.options");
            }
        }
        var builtIn = new HashSet<string> { "initial_board", "initial_archive", "wife_call", "imp", "imp_return", "ending" };
        for (int i = 0; i < content.flow.Length; i++)
        {
            string beat = content.flow[i];
            Require(!string.IsNullOrEmpty(beat), "flow[" + i + "]", "пустой этап");
            if (builtIn.Contains(beat) || orders.Contains(beat)) continue;
            Require(beat.StartsWith("call_", StringComparison.Ordinal) && orders.Contains(beat.Substring(5)),
                "flow[" + i + "]", "неизвестный этап " + beat);
            var callOrder = content.orders.First(x => x.id == beat.Substring(5));
            Require(callOrder.calls != null, "flow[" + i + "]", "для звонка отсутствует calls");
            Require(new[] { "lantern", "conductor", "doors" }.Contains(callOrder.id),
                "flow[" + i + "]", "звонок требует поддерживаемого набора исходов");
        }
        foreach (var puzzle in content.puzzles)
        {
            Reference(documents, puzzle.onCompleteDocument, "puzzles.onCompleteDocument");
            Require(puzzle.rows != null, "puzzles[" + puzzle.id + "].rows", "отсутствуют строки");
        }
    }

    private static void CheckRect(float[] rect, string path)
    {
        if (rect == null || rect.Length == 0) return;
        Require(rect.Length == 4 && rect.All(x => !float.IsNaN(x) && !float.IsInfinity(x)) &&
            rect[0] >= 0 && rect[1] >= 0 && rect[2] > 0 && rect[3] > 0 &&
            rect[0] + rect[2] <= 1.001f && rect[1] + rect[3] <= 1.001f,
            path, "область должна находиться внутри изображения");
    }

    public static string OverridePath =>
        Environment.GetEnvironmentVariable("POSTCRIPT_CONTENT_PATH") ??
        Path.Combine(Application.streamingAssetsPath, "Campaign", "Content.json");

    public static bool TryRead(out DemoContent content, out string error)
    {
        content = null;
        try
        {
            string path = OverridePath;
            string json = File.Exists(path) ? File.ReadAllText(path) : Resources.Load<TextAsset>("Demo/Content").text;
            return TryParse(json, out content, out error);
        }
        catch (Exception exception)
        {
            error = exception.Message;
            return false;
        }
    }
}
