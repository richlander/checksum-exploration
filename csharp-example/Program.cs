var json = System.Text.Json.JsonSerializer.Serialize(new { message = "Hello, world!" });
System.Console.WriteLine(Newtonsoft.Json.Linq.JObject.Parse(json)["message"]);
