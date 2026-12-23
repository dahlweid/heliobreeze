using System.Globalization;
using System.Net;
using System.Xml;
using System.Xml.Linq;
using HelioBreeze.Contracts;
using HelioBreeze.Device;
using HelioBreeze.Device.Discovery;

namespace HelioBreeze.Server.Unit;

internal static class ScheduleWebClient
{
    public static async Task<WeeklySchedule> ReadAsync(
        Uri origin, string password, TimeSpan requestTimeout, TimeProvider clock, CancellationToken stoppingToken)
    {
        using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false })
        {
            BaseAddress = origin,
            Timeout = requestTimeout,
            MaxResponseContentBufferSize = 256 * 1024,
        };

        try
        {
            using (var probe = await client.GetAsync("/", HttpCompletionOption.ResponseHeadersRead, stoppingToken))
            {
                if (!probe.Headers.Server.ToString().Contains(HeliosDiscovery.WebServerMarker, StringComparison.OrdinalIgnoreCase))
                    throw Protocol("The schedule host did not identify as an easyControls web server.");
            }

            using (var login = await PostAsync("/info.htm", $"v00402={WebUtility.UrlEncode(password)}", "/index.htm"))
            {
                CheckAuthorization(login.StatusCode);
                // Some versions redirect after login. Never follow it; the XML response verifies access.
                if (!login.IsSuccessStatusCode && login.StatusCode is not (HttpStatusCode.Found or HttpStatusCode.SeeOther))
                    throw Protocol("The easyControls web server returned an unexpected login status.");
            }

            var values = await ReadValuesAsync("/data/werte9.xml");
            var profile = ReadNumber(values, "v00901", 5);
            var days = new List<ScheduleDay>(7);
            if (profile != 5)
            {
                for (var day = 1; day <= 7; day++)
                {
                    var dayValues = await ReadValuesAsync($"/data/werte9{profile}{day}.xml");
                    var intervals = new List<ScheduleInterval>(10);
                    for (var slot = 0; slot < 10; slot++)
                    {
                        var level = ReadNumber(dayValues, $"v0093{slot}", 4);
                        var from = ReadTime(dayValues, $"v0094{slot}");
                        var to = ReadTime(dayValues, $"v0095{slot}");
                        if (!(level == 0 && from == "00:00" && to == "00:00"))
                            intervals.Add(new ScheduleInterval(from, to, level));
                    }
                    days.Add(new ScheduleDay(day, intervals));
                }
            }
            return new WeeklySchedule(profile, clock.GetUtcNow(), days);
        }
        catch (HttpRequestException)
        {
            throw new HeliosException(HeliosErrorKind.Unreachable, "The easyControls web server could not be reached or did not complete the response.");
        }
        catch (OperationCanceledException) when (!stoppingToken.IsCancellationRequested)
        {
            throw new HeliosException(HeliosErrorKind.Timeout, "The easyControls web request timed out.");
        }
        catch (XmlException)
        {
            throw Protocol("The easyControls schedule response was not valid XML.");
        }

        async Task<HttpResponseMessage> PostAsync(string path, string body, string referer)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = new StringContent(body) };
            request.Headers.Referrer = new Uri(origin, referer);
            return await client.SendAsync(request, stoppingToken);
        }

        async Task<Dictionary<string, string>> ReadValuesAsync(string path)
        {
            using var response = await PostAsync(path, $"xml={path}", "/woche.htm");
            CheckAuthorization(response.StatusCode);
            if (response.StatusCode is HttpStatusCode.Found or HttpStatusCode.SeeOther)
                throw LoginFailed();
            if (!response.IsSuccessStatusCode)
                throw Protocol("The easyControls web server did not return a schedule file.");
            var text = await response.Content.ReadAsStringAsync(stoppingToken);
            if (text.Contains("v00402", StringComparison.OrdinalIgnoreCase))
                throw LoginFailed();

            using var reader = XmlReader.Create(new StringReader(text), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit });
            var xml = XDocument.Load(reader);
            var ids = xml.Descendants("ID").ToArray();
            var values = xml.Descendants("VA").ToArray();
            if (ids.Length == 0 || ids.Length != values.Length)
                throw Protocol("The easyControls schedule response had no matching ID and value pairs.");

            var fields = new Dictionary<string, string>(StringComparer.Ordinal);
            for (var i = 0; i < ids.Length; i++)
                if (!fields.TryAdd(ids[i].Value.Trim(), values[i].Value.Trim()))
                    throw Protocol("The easyControls schedule response contained a duplicate ID.");
            return fields;
        }
    }

    private static int ReadNumber(Dictionary<string, string> values, string id, int max) =>
        values.TryGetValue(id, out var value) && int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            && number >= 0 && number <= max
            ? number
            : throw Protocol($"The easyControls schedule response had a missing or invalid {id}.");

    private static string ReadTime(Dictionary<string, string> values, string id) =>
        values.TryGetValue(id, out var value) && TimeOnly.TryParseExact(value, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out _)
            ? value
            : throw Protocol($"The easyControls schedule response had a missing or invalid {id}.");

    private static void CheckAuthorization(HttpStatusCode status)
    {
        if (status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            throw LoginFailed();
    }

    private static ControllerException LoginFailed() =>
        new(ControllerException.ScheduleLoginFailed, "The easyControls web login was rejected. Check the password and restart the controller before retrying.");

    private static HeliosException Protocol(string message) => new(HeliosErrorKind.Protocol, message);
}
