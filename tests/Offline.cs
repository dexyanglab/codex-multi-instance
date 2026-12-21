#if !PANEDECK_OFFLINE
#error Use tests/Run-Offline.ps1 to build this fixture in isolation.
#endif
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using Obj = System.Collections.Generic.Dictionary<string, object>;

// The test binary is its own stdio server. No installed client is invoked.
class Offline
{
    public static int Main(string[] args)
    {
        try {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            Guid token;
            const string prefix = "PaneDeck-test-";
            string name = new DirectoryInfo(baseDir).Name;
            if (!name.StartsWith(prefix) || !Guid.TryParseExact(name.Substring(prefix.Length), "N", out token))
                throw new Exception("Run this fixture from its isolated build directory.");
            if (args.Length == 0) Hub.RunOffline();
            else if (args[0] == "app-server" && args[1] == "--stdio") Hub.MockServer(args);
            else throw new Exception("Unexpected test command");
            return 0;
        } catch (Exception error) {
            Console.Error.WriteLine(error);
            return 1;
        }
    }
}

partial class Hub
{
    static string cli() { return typeof(Offline).Assembly.Location; }
    static string Project { get { return Path.Combine(root, "Sample project"); } }
    static string Sent { get { return Path.Combine(root, "mock-turns.txt"); } }
    static string Email(int slot) { return "reader" + slot + "@example.invalid"; }
    static string TestOwner(int slot) { return OwnerKey(slot, Email(slot), "Example Team"); }
    static string ThreadName(int slot) { return "00000000-0000-4000-8000-00000000000" + slot; }
    static string Case {
        get { return Environment.GetEnvironmentVariable("PANEDECK_TEST_CASE"); }
        set { Environment.SetEnvironmentVariable("PANEDECK_TEST_CASE", value); }
    }
    static void AssertTest(bool ok, string label)
    {
        if (!ok) throw new Exception("Failed: " + label);
    }
    static void MustFail<T>(Action action, string label) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new Exception("Expected rejection: " + label);
    }

    internal static void RunOffline()
    {
        Case = "normal";
        AssertTest(user == Path.Combine(root, "profile") && Preferences.FileName.StartsWith(Path.Combine(root, "settings")),
            "isolated settings and home");
        Directory.CreateDirectory(Project);
        var chats = new List<ChatRef>();
        for (int slot = 1; slot <= 5; slot++) {
            AssertTest(home(slot).StartsWith(root) && data(slot).StartsWith(root), "isolated slot " + slot);
            Directory.CreateDirectory(home(slot));
            Directory.CreateDirectory(data(slot));
            var chat = ListChats(slot, null).Items.Single();
            AssertTest(chat.Slot == slot && chat.Owner == TestOwner(slot) && chat.Id == ThreadName(slot)
                && chat.Cwd == Project && chat.Title == "演示 " + slot, "slot metadata " + slot);
            var page = ReadChat(chat, null);
            AssertTest(page.Items.Count == 2 && page.Items[0].Role == "user" && page.Items[0].Text == "提问 " + slot
                && page.Items[1].Role == "assistant" && page.Items[1].Text == "回答 " + slot, "visible messages " + slot);
            chats.Add(chat);
        }
        AssertTest(!CanContinueAt(home(2)) && !CanContinueAt(data(4)) && !CanContinueAt(user)
            && CanContinueAt(Project), "directory guard");
        Console.WriteLine("PASS Five isolated sources, project paths and visible UTF-8 messages");

        var source = chats[0];
        AssertTest(TestOwner(1) != OwnerKey(1, Email(1), "Other Team") &&
                   TestOwner(1) != OwnerKey(2, Email(1), "Example Team") &&
                   TestOwner(1) != OwnerKey(1, Email(2), "Example Team"), "slot, workspace and account binding");
        AssertTest(ResolveChats(1, source.Owner, new[] {source.Id}).Single().Id == source.Id, "reference resolution");
        foreach (var scenario in new[] {"wrong-home", "switch-email", "switch-workspace"}) {
            Case = scenario;
            MustFail<ChatReadError>(() => ReadChat(source, null), scenario);
        }
        Case = "normal";
        Console.WriteLine("PASS Wrong home and identity changes during reads are rejected");

        string file = ChatIndex.DefaultPath;
        var index = new ChatIndex(file);
        foreach (var entry in chats) index.Save(entry, entry == source);
        index = new ChatIndex(file);
        AssertTest(!index.Damaged && index.Entries.Count == 5 && index.Find(source).Pin, "index round trip");
        var clear = ProtectedData.Unprotect(File.ReadAllBytes(file), null, DataProtectionScope.CurrentUser);
        var rows = new JavaScriptSerializer().Deserialize<Obj[]>(Encoding.UTF8.GetString(clear));
        var fields = new HashSet<string>{"Slot", "Id", "Owner", "Pin", "Group"};
        foreach (var row in rows) {
            int slot = (int)row["Slot"];
            Guid group;
            AssertTest(fields.SetEquals(row.Keys) && val(row,"Id") == ThreadName(slot) && val(row,"Owner") == TestOwner(slot)
                && Guid.TryParse(val(row,"Group"), out group), "references only");
        }
        string damaged = Path.Combine(root, "damaged.bin");
        File.WriteAllText(damaged, "invalid");
        var bad = new ChatIndex(damaged);
        MustFail<IOException>(() => bad.Save(source, false), "damaged index");
        AssertTest(bad.Damaged && File.ReadAllText(damaged) == "invalid", "damaged index preserved");
        Console.WriteLine("PASS DPAPI, reference-only schema, pin and damaged-index protection");

        var messages = ReadChat(source, null).Items;
        messages.Last().Text += "\napi_key=do_not_show\ncontact@example.invalid\n" +
            "-----BEGIN PRIVATE KEY-----\ndummy_material\n-----END PRIVATE KEY-----";
        string brief = MakeBrief(source, messages, "");
        AssertTest(brief.Contains("提问 1") && brief.Contains("回答 1") &&
            !brief.Contains("do_not_show") && !brief.Contains("dummy_material") && !brief.Contains("@"), "redaction");
        string excerpt = MakeBrief(source, messages, "仅这一段");
        AssertTest(excerpt.Contains("仅这一段") && !excerpt.Contains("提问 1"), "selection only");
        AssertTest(!File.Exists(Sent), "browsing sent no turns");
        Console.WriteLine("PASS Redacted brief, explicit excerpt and no implicit submission");

        int calls = 0;
        Action<ChatRef> created = chat => { calls++; index.Link(source, chat); };
        foreach (var scenario in new[] {"switch-workspace", "switch-email", "active-tools"}) {
            Case = scenario;
            MustFail<InvalidOperationException>(() => StartContinuation(5, TestOwner(5), Project, excerpt, created), scenario);
        }
        AssertTest(calls == 0 && !File.Exists(Sent), "unsafe send prevented");
        Case = "normal";
        var target = StartContinuation(5, TestOwner(5), Project, excerpt, created);
        AssertTest(calls == 1 && target.Slot == 5 && target.Id != chats[4].Id &&
            File.ReadAllLines(Sent).Single() == "5", "one new turn in target");
        index = new ChatIndex(file);
        AssertTest(index.Entries.Count == 6 && index.Find(target).Group == index.Find(source).Group, "linked");
        index.Remove(target);
        index = new ChatIndex(file);
        AssertTest(index.Entries.Count == 5 && index.Find(target) == null && index.Find(source).Pin &&
            ReadChat(source, null).Items.Count == 2, "unlinked without touching source");
        Console.WriteLine("PASS Handoff guardrails, single submission, linked continuation and unlink");
    }

    // Only the explicitly listed protocol calls succeed. Simulate a target
    // account change on the second identity check, before any turn is submitted.
    internal static void MockServer(string[] args)
    {
        // Hosted workers can have redirected pipes without an attached console.
        // Bind UTF-8 streams directly instead of changing the console code pages.
        Console.SetIn(new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false)));
        Console.SetOut(new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true });
        int slot = Enumerable.Range(1,5).Single(i => String.Equals(home(i),
            Environment.GetEnvironmentVariable("CODEX_HOME"), StringComparison.OrdinalIgnoreCase));
        AssertTest(String.Equals(Environment.GetEnvironmentVariable("CODEX_ELECTRON_USER_DATA_PATH"),
            slot == 1 ? null : data(slot), StringComparison.OrdinalIgnoreCase), "data directory");
        int logins = 0;
        string original = ThreadName(slot), fresh = Guid.NewGuid().ToString("D");
        var json = new JavaScriptSerializer();
        string line;
        while ((line = Console.ReadLine()) != null) {
            var request = json.Deserialize<Obj>(line);
            var p = sub(request, "params");
            string method = val(request,"method");
            object result;
            switch (method) {
                case "initialize":
                    result = new { codexHome = Case == "wrong-home" ? Project : home(slot) };
                    break;
                case "initialized": continue;
                case "account/read":
                    ++logins;
                    AssertTest(Object.Equals(p["refreshToken"], false), "no forced token refresh");
                    result = new { account = new { type = "chatgpt",
                        email = Case == "switch-email" && logins > 1 ? Email(6) : Email(slot),
                        workspaceName = Case == "switch-workspace" && logins > 1 ? "Other Team" : "Example Team" } };
                    break;
                case "thread/list":
                    AssertTest(Object.Equals(p["currentAccountOnly"], true) && Object.Equals(p["useStateDbOnly"], true),
                        "account-only indexed list");
                    result = new { data = new object[] {
                        new { id = original, name = "演示 " + slot, cwd = Project, updatedAt = 1700000000 },
                        new { id = "child", parentThreadId = original, name = "not shown" }
                    }};
                    break;
                case "thread/turns/list":
                    AssertTest(val(p,"threadId") == original, "read requested thread");
                    result = new { data = new[] {new { id = "sample", items = new object[] {
                        new { type = "userMessage", content = new[] {new { type = "text", text = "提问 " + slot }} },
                        new { type = "commandExecution", text = "omitted" },
                        new { type = "agentMessage", text = "回答 " + slot }
                    }}}};
                    break;
                case "config/read":
                    var features = args.Where(a => a.StartsWith("features.") && a.EndsWith("=false"))
                        .ToDictionary(a => a.Split('.')[1].Split('=')[0], a => false);
                    AssertTest(features.ContainsKey("shell_tool") && features.ContainsKey("plugins") &&
                        args.Contains("web_search=disabled"), "tool overrides");
                    result = new { config = new { features, web_search = "disabled", agents = new { enabled = false },
                        notify = new string[0], mcp_servers = new { sample = new {} } } };
                    break;
                case "thread/start":
                    AssertTest(val(p,"cwd") == Project && val(p,"sandbox") == "read-only" && val(p,"approvalPolicy") == "never"
                        && Object.Equals(sub(p,"config")["mcp_servers.sample.enabled"], false), "new isolated thread");
                    result = new { thread = new { id = fresh, cwd = Project, ephemeral = false, turns = new object[0] },
                        cwd = Project, modelProvider = "openai", approvalPolicy = "never",
                        sandbox = new { type = "readOnly", networkAccess = false } };
                    break;
                case "mcpServerStatus/list":
                    result = new { data = new[] {new { runtimeStatus = Case == "active-tools" ? "ready" : "disabled",
                        tools = new {} }} };
                    break;
                case "turn/start":
                    File.AppendAllText(Sent, slot + Environment.NewLine);
                    var input = ((System.Collections.IEnumerable)p["input"]).Cast<Obj>().Single();
                    AssertTest(logins >= 2 && val(p,"threadId") == fresh && val(input,"text").Contains("仅这一段")
                        && val(sub(p,"sandboxPolicy"),"type") == "readOnly", "reviewed input and safe target");
                    var turn = new { id = "new-turn", status = "completed" };
                    Console.WriteLine(json.Serialize(new { method = "turn/completed", @params = new { threadId = fresh, turn } }));
                    result = new { turn };
                    break;
                default: throw new InvalidOperationException("Unexpected RPC: " + method);
            }
            Console.WriteLine(json.Serialize(new { id = request["id"], result }));
        }
    }
}
