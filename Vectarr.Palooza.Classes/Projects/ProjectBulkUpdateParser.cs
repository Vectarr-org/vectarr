using System.Text.Json;

namespace Vectarr.Palooza.Classes.Projects
{
    public sealed class ProjectLineBulkUpdate
    {
        public List<int> LineIds { get; set; } = new();
        public bool SetStatus { get; set; }
        public string? Status { get; set; }
        public bool SetKind { get; set; }
        public string? Kind { get; set; }
        public bool SetCustomerNeed { get; set; }
        public string? CustomerNeed { get; set; }
        public bool SetLeadTime { get; set; }
        public string? LeadTime { get; set; }
        public bool SetShipping { get; set; }
        public string? Shipping { get; set; }

        public bool HasField => SetStatus || SetKind || SetCustomerNeed || SetLeadTime || SetShipping;
    }

    /// <summary>
    /// Bulk update body. Only properties present in the JSON are applied.
    /// A blank string clears customerNeed, leadTime, or shipping.
    /// </summary>
    public static class ProjectBulkUpdateParser
    {
        public static bool TryParse(string? json, out ProjectLineBulkUpdate? update, out string? error)
        {
            update = null;
            error = null;
            if (string.IsNullOrWhiteSpace(json))
            {
                error = "A bulk update body is required.";
                return false;
            }

            try
            {
                using var doc = JsonDocument.Parse(json);
                if (doc.RootElement.ValueKind != JsonValueKind.Object)
                {
                    error = "The bulk update body must be a JSON object.";
                    return false;
                }

                var root = doc.RootElement;
                if (!TryProperty(root, "lineIds", out var idsElement) || idsElement.ValueKind != JsonValueKind.Array)
                {
                    error = "lineIds must be an array of line ids.";
                    return false;
                }

                var ids = new List<int>();
                foreach (var item in idsElement.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Number || !item.TryGetInt32(out var id) || id < 1)
                    {
                        error = "lineIds must contain positive integers.";
                        return false;
                    }

                    ids.Add(id);
                }

                if (ids.Count == 0)
                {
                    error = "Choose at least one line.";
                    return false;
                }

                var parsed = new ProjectLineBulkUpdate { LineIds = ids };
                if (TryProperty(root, "status", out var status))
                {
                    parsed.SetStatus = true;
                    parsed.Status = status.ValueKind == JsonValueKind.String ? status.GetString() : null;
                }

                if (TryProperty(root, "kind", out var kind))
                {
                    parsed.SetKind = true;
                    parsed.Kind = kind.ValueKind == JsonValueKind.String ? kind.GetString() : null;
                }

                if (TryProperty(root, "customerNeed", out var need))
                {
                    parsed.SetCustomerNeed = true;
                    parsed.CustomerNeed = need.ValueKind == JsonValueKind.String ? need.GetString() : null;
                }

                if (TryProperty(root, "leadTime", out var lead))
                {
                    parsed.SetLeadTime = true;
                    parsed.LeadTime = lead.ValueKind == JsonValueKind.String ? lead.GetString() : null;
                }

                if (TryProperty(root, "shipping", out var shipping))
                {
                    parsed.SetShipping = true;
                    parsed.Shipping = shipping.ValueKind == JsonValueKind.String ? shipping.GetString() : null;
                }

                if (!parsed.HasField)
                {
                    error = "Set at least one of status, kind, customerNeed, leadTime, or shipping.";
                    return false;
                }

                update = parsed;
                return true;
            }
            catch (JsonException)
            {
                error = "The bulk update body is not valid JSON.";
                return false;
            }
        }

        private static bool TryProperty(JsonElement root, string name, out JsonElement value)
        {
            foreach (var property in root.EnumerateObject())
            {
                if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    value = property.Value;
                    return true;
                }
            }

            value = default;
            return false;
        }
    }
}
