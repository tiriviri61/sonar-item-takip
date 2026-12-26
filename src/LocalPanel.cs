using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Threading;

namespace Sonar
{
    // Construct only after an explicit user request. One short request per socket.
    // No filesystem serving, remote binding, cookies, CORS, capture or control API.
    public sealed class LocalPanel : IDisposable
    {
        const int HeaderLimit = 16384, BodyLimit = 4096;
        static readonly Encoding Utf8 = new UTF8Encoding(false, true);
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        readonly Dispatcher ui;
        readonly Book book;
        readonly Func<string> status;
        readonly Action changed;
        readonly TcpListener listener;
        readonly string host, origin, key, nonce;
        readonly byte[] html;
        volatile bool disposed;
        int clients;

        public string Url { get { return origin + "/#" + key; } }

        static string Token()
        {
            byte[] bytes = new byte[32];
            using (var random = RandomNumberGenerator.Create()) random.GetBytes(bytes);
            return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        static string Embed(Match match)
        {
            using (var stream = typeof(LocalPanel).Assembly.GetManifestResourceStream(match.Value))
            {
                if (stream == null) throw new InvalidOperationException("Eksik görsel kaynağı: " + match.Value);
                using (var bytes = new MemoryStream())
                {
                    stream.CopyTo(bytes);
                    return "data:image/" + match.Groups[1].Value + ";base64," + Convert.ToBase64String(bytes.GetBuffer(), 0, (int)bytes.Length);
                }
            }
        }

        public LocalPanel(Book book, Func<string> status, Action changed)
        {
            if (book == null || status == null || changed == null) throw new ArgumentNullException();
            this.book = book;
            this.status = status;
            this.changed = changed;
            ui = Dispatcher.CurrentDispatcher;
            key = Token();
            nonce = Token();
            using (var stream = typeof(LocalPanel).Assembly.GetManifestResourceStream("Panel.html"))
            {
                if (stream == null) throw new InvalidOperationException("Panel kaynağı bulunamadı.");
                using (var reader = new StreamReader(stream, Utf8))
                {
                    string page = Regex.Replace(reader.ReadToEnd(), @"<script(?=\s|>)",
                        "<script nonce=\"" + nonce + "\"", RegexOptions.IgnoreCase);
                    // Only compiled resources can be embedded, never arbitrary local paths.
                    html = Utf8.GetBytes(Regex.Replace(page, @"assets/(?:[0-9]{8}|realms)\.(png|webp)", Embed));
                }
            }
            listener = new TcpListener(IPAddress.Loopback, 0);
            listener.ExclusiveAddressUse = true;
            try
            {
                listener.Start(8);
                host = "127.0.0.1:" + ((IPEndPoint)listener.LocalEndpoint).Port.ToString(Inv);
                origin = "http://" + host;
                new Thread(Accept) { IsBackground = true, Name = "Sonar Local" }.Start();
            }
            catch { listener.Stop(); throw; }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            listener.Stop();
        }

        void Accept()
        {
            while (!disposed)
            {
                TcpClient client;
                try { client = listener.AcceptTcpClient(); }
                catch (SocketException) { return; }
                catch (ObjectDisposedException) { return; }
                catch (InvalidOperationException) { return; }
                // A speculative browser connection may disappear immediately.
                IPEndPoint remote;
                try { remote = client.Client.RemoteEndPoint as IPEndPoint; }
                catch (SocketException) { client.Close(); continue; }
                catch (ObjectDisposedException) { client.Close(); continue; }
                if (disposed || remote == null || !IPAddress.IsLoopback(remote.Address))
                { client.Close(); continue; }
                if (Interlocked.Increment(ref clients) > 12 ||
                    !ThreadPool.QueueUserWorkItem(Serve, client))
                {
                    Interlocked.Decrement(ref clients);
                    client.Close();
                }
            }
        }

        sealed class Response
        {
            public int Code = 200;
            public object Json;
            public byte[] Bytes;
            public string Type;
        }

        static Response Fail(int code, string text)
        {
            return new Response { Code = code, Json = new { error = text } };
        }

        static Response Bad() { return Fail(400, "İstek biçimini ve alanları kontrol edin."); }
        static Response Deny() { return Fail(403, "Erişim reddedildi. Paneli uygulamadan açın."); }
        static Response Missing() { return Fail(404, "Kayıt veya sayfa bulunamadı."); }

        void Serve(object connection)
        {
            try
            {
                using (var client = (TcpClient)connection)
                using (var stream = client.GetStream())
                {
                    client.SendTimeout = 5000;
                    Response response;
                    try { response = Handle(stream); }
                    catch (ArgumentException) { response = Bad(); }
                    catch (FormatException) { response = Bad(); }
                    catch (InvalidOperationException) { response = Bad(); }
                    catch (OverflowException) { response = Bad(); }
                    if (disposed) return;
                    var json = new JavaScriptSerializer { MaxJsonLength = Int32.MaxValue };
                    byte[] body = response.Bytes ?? Utf8.GetBytes(json.Serialize(response.Json));
                    string type = response.Type ?? "application/json; charset=utf-8";
                    string reason = response.Code == 200 ? "OK" : response.Code == 404 ? "Not Found" :
                        response.Code == 403 ? "Forbidden" : response.Code == 503 ? "Service Unavailable" :
                        response.Code == 409 ? "Conflict" : response.Code == 413 ? "Payload Too Large" : "Bad Request";
                    string head = "HTTP/1.1 " + response.Code.ToString(Inv) + " " + reason + "\r\n" +
                        "Connection: close\r\nCache-Control: no-store\r\nReferrer-Policy: no-referrer\r\n" +
                        "X-Content-Type-Options: nosniff\r\nX-Frame-Options: DENY\r\n" +
                        "Cross-Origin-Resource-Policy: same-origin\r\nCross-Origin-Opener-Policy: same-origin\r\n" +
                        "Content-Security-Policy: default-src 'none'; script-src 'nonce-" + nonce + "'; " +
                        "style-src 'unsafe-inline'; img-src data:; connect-src 'self'; " +
                        "base-uri 'none'; frame-ancestors 'none'; form-action 'none'\r\n" +
                        (type.StartsWith("text/csv") ? "Content-Disposition: attachment; filename=\"sonar.csv\"\r\n" : "") +
                        "Content-Type: " + type + "\r\nContent-Length: " + body.Length.ToString(Inv) + "\r\n\r\n";
                    byte[] headers = Encoding.ASCII.GetBytes(head);
                    stream.Write(headers, 0, headers.Length);
                    stream.Write(body, 0, body.Length);
                }
            }
            // A disconnected browser must not interrupt the tracker.
            catch (IOException) { }
            catch (SocketException) { }
            catch (ObjectDisposedException) { }
            catch (InvalidOperationException) { }
            catch (ArgumentException) { }
            finally { Interlocked.Decrement(ref clients); }
        }

        Response Handle(NetworkStream stream)
        {
            var timer = System.Diagnostics.Stopwatch.StartNew();
            byte[] bytes = new byte[HeaderLimit + BodyLimit];
            int used = 0, pos = 0, end = -1;
            while (end < 0)
            {
                if (used >= HeaderLimit || timer.ElapsedMilliseconds >= 4000) return Bad();
                stream.ReadTimeout = Math.Max(1, 4000 - (int)timer.ElapsedMilliseconds);
                int n = stream.Read(bytes, used, HeaderLimit - used);
                if (n == 0) return Bad();
                used += n;
                for (; pos + 3 < used; pos++)
                    if (bytes[pos] == 13 && bytes[pos+1] == 10 && bytes[pos+2] == 13 && bytes[pos+3] == 10)
                    { end = pos + 4; break; }
            }
            string[] lines = Encoding.ASCII.GetString(bytes, 0, end - 4)
                .Split(new[] { "\r\n" }, StringSplitOptions.None);
            string[] request = lines[0].Split(' ');
            if (request.Length != 3 || request[2] != "HTTP/1.1" || lines.Length > 80) return Bad();
            string method = request[0], route = request[1];
            if (method != "GET" && method != "POST") return Bad();
            var h = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string line in lines.Skip(1))
            {
                int split = line.IndexOf(':');
                if (split < 1 || line.Any(Char.IsControl)) return Bad();
                string name = line.Substring(0, split);
                if (h.ContainsKey(name) || !Regex.IsMatch(name, @"^[A-Za-z0-9-]+$")) return Bad();
                h.Add(name, line.Substring(split + 1).Trim());
            }
            if (!h.ContainsKey("Host") || h["Host"] != host ||
                (h.ContainsKey("Origin") && h["Origin"] != origin) ||
                (method == "POST" && !h.ContainsKey("Origin"))) return Deny();
            if (h.ContainsKey("Transfer-Encoding") || h.ContainsKey("Expect")) return Bad();
            int length = 0;
            if (h.ContainsKey("Content-Length") &&
                !Int32.TryParse(h["Content-Length"], NumberStyles.None, Inv, out length)) return Bad();
            if (length > BodyLimit) return Fail(413, "İstek çok büyük.");
            if ((method == "GET" && length != 0) || used > end + length) return Bad();
            if (route == "/" && method == "GET")
                return new Response { Type = "text/html; charset=utf-8", Bytes = html };
            if (!h.ContainsKey("X-Sonar") || h["X-Sonar"] != key ||
                (h.ContainsKey("Sec-Fetch-Site") && h["Sec-Fetch-Site"] != "same-origin")) return Deny();

            Dictionary<string, object> input = null;
            if (method == "POST")
            {
                if (route != "/api/price" && route != "/api/drop" && route != "/api/remove" &&
                    route != "/api/costs" && route != "/api/label" && route != "/api/totals") return Missing();
                if (!h.ContainsKey("Content-Type") || length == 0 ||
                    !String.Equals(h["Content-Type"].Split(';')[0].Trim(), "application/json", StringComparison.OrdinalIgnoreCase))
                    return Bad();
                while (used < end + length)
                {
                    if (timer.ElapsedMilliseconds >= 4000) return Bad();
                    stream.ReadTimeout = Math.Max(1, 4000 - (int)timer.ElapsedMilliseconds);
                    int n = stream.Read(bytes, used, end + length - used);
                    if (n == 0) return Bad();
                    used += n;
                }
                var parser = new JavaScriptSerializer { MaxJsonLength = BodyLimit, RecursionLimit = 4 };
                string payload = Utf8.GetString(bytes, end, length);
                if (payload.IndexOf("__type", StringComparison.OrdinalIgnoreCase) >= 0) return Bad();
                input = parser.DeserializeObject(payload) as Dictionary<string, object>;
                if (input == null) return Bad();
            }
            else if (route != "/api/state" && !Regex.IsMatch(route, @"^/api/(?:run|export)\?id=[a-f0-9]{32}$"))
                return Missing();

            if (disposed || ui.HasShutdownStarted) return Deny();
            var job = ui.BeginInvoke(DispatcherPriority.Background, new Func<Response>(delegate {
                if (disposed) return Deny();
                try { return Api(route, input); }
                catch (ArgumentException) { return Bad(); }
                catch (FormatException) { return Bad(); }
                catch (Exception) { return Fail(503, "Kayıt işlemi tamamlanamadı. Uygulamayı kontrol edin."); }
            }));
            if (job.Wait(TimeSpan.FromSeconds(6)) != DispatcherOperationStatus.Completed)
            {
                job.Abort();
                return Fail(503, "Uygulama meşgul. Listeyi yenileyin.");
            }
            return (Response)job.Result;
        }

        static string Stamp(DateTime dt) { return dt.ToString("yyyy-MM-dd'T'HH:mm:ss.fffzzz", Inv); }

        static object Summary(Run run)
        {
            long count = 0, unpriced = 0;
            decimal total = 0;
            int review = 0;
            foreach (Drop d in run.Drops)
            {
                if (d.Review) { review++; continue; }
                count += d.Qty;
                if (d.Price.HasValue) total += (decimal)d.Qty * d.Price.Value;
                else unpriced += d.Qty;
            }
            return new { id = run.Id, start = Stamp(run.Start), end = run.End.HasValue ? Stamp(run.End.Value) : null,
                monster = run.Monster, location = run.Location, note = run.Note,
                seconds = run.Seconds, count, total, review, unpriced,
                costs = run.Costs == null ? null : run.Costs.Summary(run.Seconds) };
        }

        sealed class ItemTotal
        {
            public long Qty, Unpriced;
            public decimal Value;
        }

        Response Totals(Dictionary<string, object> input)
        {
            object raw;
            if (input == null || input.Count != 1 || !input.TryGetValue("runs", out raw)) return Bad();
            var list = raw as System.Collections.IList;
            if (list == null || list.Count < 1 || list.Count > 75) return Bad();
            var selected = new HashSet<string>(StringComparer.Ordinal);
            foreach (object value in list)
            {
                string id = value as string;
                Guid parsed;
                if (id == null || id.Length != 32 || !Guid.TryParseExact(id, "N", out parsed) ||
                    id != parsed.ToString("N") || !selected.Add(id)) return Bad();
            }
            var sessions = book.Runs.Where(r => selected.Contains(r.Id)).ToArray();
            if (sessions.Length != selected.Count) return Missing();
            var items = new Dictionary<string, ItemTotal>(StringComparer.OrdinalIgnoreCase);
            foreach (Run session in sessions)
                foreach (Drop drop in session.Drops)
                {
                    if (drop.Review) continue;
                    ItemTotal total;
                    if (!items.TryGetValue(drop.Item, out total))
                    {
                        total = new ItemTotal();
                        items.Add(drop.Item, total);
                    }
                    total.Qty += drop.Qty;
                    if (drop.Price.HasValue) total.Value += (decimal)drop.Qty * drop.Price.Value;
                    else total.Unpriced += drop.Qty;
                }
            return new Response { Json = new {
                items = items.OrderByDescending(p => p.Value.Qty).ThenBy(p => p.Key, StringComparer.OrdinalIgnoreCase)
                    .Select(p => new { item = p.Key, qty = p.Value.Qty, value = p.Value.Value,
                        unpriced = p.Value.Unpriced }).ToArray()
            } };
        }

        Response Label(Dictionary<string, object> input)
        {
            bool hasNote = input.ContainsKey("note");
            if (input.Count != (hasNote ? 4 : 3) ||
                !input.ContainsKey("monster") || !(input["monster"] is string) ||
                !input.ContainsKey("location") || !(input["location"] is string) ||
                (hasNote && input["note"] != null && !(input["note"] is string))) return Bad();
            string id = Field(input, "run", 32);
            Run run = book.Runs.Find(r => r.Id == id);
            if (run == null) return Missing();
            if (!run.End.HasValue)
                return Fail(409, "Devam eden farmın bilgilerini takip uygulamasında düzenleyin.");
            try
            {
                book.Label(run, (string)input["monster"], (string)input["location"],
                    hasNote ? (string)input["note"] : run.Note);
            }
            catch (ArgumentException) { return Fail(400, "Yaratık veya bölge girin. Alanların uzunluğunu kontrol edin."); }
            changed();
            return new Response { Json = new { ok = true } };
        }

        static string Field(Dictionary<string,object> input, string name, int limit)
        {
            object raw;
            if (!input.TryGetValue(name, out raw) || !(raw is string)) throw new FormatException();
            string value = ((string)raw).Trim();
            if (value.Length == 0 || value.Length > limit || value.Any(Char.IsControl)) throw new FormatException();
            Utf8.GetByteCount(value);
            return value;
        }

        static long? Price(Dictionary<string,object> input)
        {
            object raw;
            if (!input.TryGetValue("price", out raw)) throw new FormatException();
            if (raw == null) return null;
            if (!(raw is int || raw is long)) throw new FormatException();
            long value = Convert.ToInt64(raw, Inv);
            if (value < 0 || value > 9007199254740991L) throw new FormatException();
            return value;
        }

        static long Number(Dictionary<string, object> input, string key)
        {
            object raw;
            if (!input.TryGetValue(key, out raw) || !(raw is int || raw is long)) throw new FormatException();
            return Convert.ToInt64(raw, Inv);
        }
        Response SetCosts(Dictionary<string, object> input)
        {
            if (input.Count != 6 || !input.ContainsKey("overrideCount")) return Bad();
            string id = Field(input, "run", 32);
            Run r = book.Runs.Find(x => x.Id == id);
            if (r == null) return Missing();
            checked
            {
                book.Configure(r, new FarmCosts((int)Number(input, "characters"), Number(input, "geniePrice"),
                    Number(input, "hammerPrice"), (int)Number(input, "freeMinutes"),
                    input["overrideCount"] == null ? (int?)null : (int)Number(input, "overrideCount")));
            }
            changed();
            return new Response { Json = new { ok = true } };
        }

        // All mutable data and callbacks remain on the application's dispatcher.
        Response Api(string route, Dictionary<string, object> input)
        {
            if (route == "/api/totals") return Totals(input);
            if (route == "/api/costs") return SetCosts(input);
            if (route == "/api/label") return Label(input);
            if (route == "/api/state")
            {
                Run active = book.Runs.LastOrDefault(r => !r.End.HasValue);
                return new Response { Json = new {
                    status = status(), revision = book.Revision, current = active == null ? null : active.Id,
                    runs = book.Runs.AsEnumerable().Reverse().Select(Summary).ToArray(),
                    prices = book.Prices.OrderBy(p => p.Key).Select(p => new { item = p.Key, price = p.Value }).ToArray()
                } };
            }
            if (input == null)
            {
                string id = route.Substring(route.IndexOf('=') + 1);
                Run r = book.Runs.Find(x => x.Id == id);
                if (r == null) return Missing();
                if (route.StartsWith("/api/export?", StringComparison.Ordinal))
                {
                    using (var stream = new MemoryStream())
                    {
                        Book.Export(r, stream);
                        return new Response { Type = "text/csv; charset=utf-8", Bytes = stream.ToArray() };
                    }
                }
                return new Response { Json = new {
                    id = r.Id, start = Stamp(r.Start), end = r.End.HasValue ? Stamp(r.End.Value) : null,
                    monster = r.Monster, location = r.Location, note = r.Note,
                    roster = r.End.HasValue ? new string[0] : book.PartyRoster,
                    costs = r.Costs == null ? null : r.Costs.Summary(r.Seconds),
                    repairs = (r.Costs == null ? Enumerable.Empty<Repair>() : r.Costs.Repairs).Select(e => new {
                        second = e.Second, qty = e.Qty, source = e.Durability ? "durability" : "stock",
                        before = e.Before, after = e.After, at = Stamp(e.At), gap = e.Gap
                    }).ToArray(),
                    seconds = r.Seconds, drops = r.Drops.Select(d => new {
                        id = d.Id, player = d.Player, item = d.Item, at = Stamp(d.At),
                        qty = d.Qty, price = d.Price, review = d.Review, text = d.Text ?? "", alert = d.Alert
                    }).ToArray()
                } };
            }
            if (route == "/api/price")
            {
                if (input.Count != 2) return Bad();
                book.Price(Field(input, "item", 150), Price(input));
            }
            else
            {
                string run = Field(input, "run", 32);
                Run r = book.Runs.Find(x => x.Id == run);
                if (r == null) return Missing();
                if (!input.ContainsKey("id")) return Bad();
                Drop existing = null;
                if (input["id"] != null)
                {
                    string id = Field(input, "id", 32);
                    existing = r.Drops.Find(d => d.Id == id);
                    if (existing == null) return Missing();
                }
                if (route == "/api/remove")
                {
                    if (input.Count != 2 || existing == null) return Bad();
                    book.Remove(r, existing);
                }
                else
                {
                    if (input.Count != 6 || !input.ContainsKey("qty") || !(input["qty"] is int) || (int)input["qty"] < 1)
                        return Fail(400, "Adet pozitif bir tam sayı olmalı.");
                    book.Save(r, new Drop {
                        Id = existing == null ? null : existing.Id,
                        At = existing == null ? DateTime.Now : existing.At,
                        Text = existing == null ? "" : existing.Text,
                        Player = Field(input, "player", 40), Item = Field(input, "item", 150),
                        Qty = (int)input["qty"], Price = Price(input), Review = false
                    });
                }
            }
            changed();
            return new Response { Json = new { ok = true } };
        }
    }
}
