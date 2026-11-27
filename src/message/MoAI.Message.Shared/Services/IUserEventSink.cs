using MoAI.Message.Models;

namespace MoAI.Message.Services;

/// <summary>
/// 用户事件旁路出口；实现不得把个人事件广播至无关接入.
/// </summary>
public interface IUserEventSink
{
    /// <summary>
    /// 分发至经过授权的用户订阅.
    /// </summary>
    /// <param name="userIds">目标用户.</param>
    /// <param name="item">事件，不含消息正文.</param>
    /// <param name="cancellationToken">取消令牌.</param>
    /// <returns>Task.</returns>
    Task PushAsync(IReadOnlyCollection<long> userIds, EventPushItem item, CancellationToken cancellationToken);
}
