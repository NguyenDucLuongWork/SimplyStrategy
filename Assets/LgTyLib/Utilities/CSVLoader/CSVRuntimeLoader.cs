using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

public static class CSVRuntimeLoader
{
    public static List<T> Load<T>(TextAsset csv)
    {
        string json = CSVToJson(csv.text);

        // Wrap JSON for Unity
        string wrapped = "{ \"items\": " + json + "}";

        Wrapper<T> result = JsonUtility.FromJson<Wrapper<T>>(wrapped);

        return result.items;
    }

    static string CSVToJson(string csv)
    {
        var lines = csv.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);

        if (lines.Length <= 1) return "[]";

        string[] headers = lines[0].Split(',');

        StringBuilder sb = new StringBuilder();
        sb.Append("[");

        for (int i = 1; i < lines.Length; i++)
        {
            string[] values = lines[i].Split(',');

            sb.Append("{");

            for (int j = 0; j < headers.Length; j++)
            {
                string key = headers[j].Trim();
                string value = values[j].Trim();

                // detect number or string
                if (int.TryParse(value, out _) || float.TryParse(value, out _))
                    sb.Append($"\"{key}\": {value}");
                else
                    sb.Append($"\"{key}\": \"{value}\"");

                if (j < headers.Length - 1)
                    sb.Append(",");
            }

            sb.Append("}");

            if (i < lines.Length - 1)
                sb.Append(",");
        }

        sb.Append("]");
        return sb.ToString();
    }
}