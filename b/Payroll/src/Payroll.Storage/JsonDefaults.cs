using System.Text.Json;
using System.Text.Json.Serialization;

namespace Payroll.Storage;

// One set of JSON settings for every file this project writes or reads.
public static class JsonDefaults
{
    public static readonly JsonSerializerOptions Options =
        new(JsonSerializerDefaults.Web)
        {
            WriteIndented = true,   // people read these files too
            Converters = { new JsonStringEnumConverter(allowIntegerValues: false) },
        };
}
