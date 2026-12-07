using AgentSmith.Contracts.Commands;
using Microsoft.Extensions.AI;

namespace AgentSmith.Application.Services.FrontDesk;

/// <summary>
/// 2026-12-06-d153d: the tools a chat front-desk turn works with. The server supplies them — they read codeably as the
/// person who wrote the chat message, through the operator MCP tools, and open a conversation for them.
/// </summary>
public interface IFrontDeskToolSurface
{
    IList<AITool> Tools(PipelineContext pipeline);
}
