using System.Text;
using AgentSmith.Contracts.Models;

namespace AgentSmith.Application.Services.FrontDesk;

/// <summary>2026-12-06-d153d: the user prompt of a front-desk turn — the thread's exchange so far and the message it answers.</summary>
public static class FrontDeskTurnPrompt
{
    public static string Build(FrontDeskExchange exchange)
    {
        ArgumentNullException.ThrowIfNull(exchange);
        var prompt = new StringBuilder();
        if (exchange.Earlier.Count > 0)
        {
            prompt.AppendLine("## This thread so far").AppendLine("Your earlier exchange with this person here, oldest first.").AppendLine();
            foreach (var line in exchange.Earlier)
                prompt.AppendLine($"{(line.FromPerson ? "Person" : "You")}: {line.Text}").AppendLine();
        }
        prompt.AppendLine("## The message").AppendLine(exchange.Message).AppendLine();
        prompt.AppendLine("## Your reply").Append("Write the reply now — it is posted to the chat thread as it is.");
        return prompt.ToString();
    }
}
