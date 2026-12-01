namespace MoAI.Database.Enums;

/// <summary>
/// 模型使用来源类型，与 ai_model_token_audit.use_type / ai_model_usage_log.use_type 对应，新增类型依次递增.
/// </summary>
public enum AiModelUseType
{
    /// <summary>
    /// 个人会话.
    /// </summary>
    UserConversation = 0,

    /// <summary>
    /// 应用.
    /// </summary>
    App = 1,

    /// <summary>
    /// 知识库.
    /// </summary>
    Knowledge = 2,

    /// <summary>
    /// 工作流.
    /// </summary>
    Workflow = 3,

    /// <summary>
    /// 开放接口直连模型（已下线的团队模型网关，存量数据保留此类型），use_resource_id 记录 access_app.id.
    /// </summary>
    OpenApi = 4,

    /// <summary>
    /// 子系统模型网关（mesh token 经 /api/subsys/ai/* 调模型），use_resource_id 记录 access_app.id.
    /// </summary>
    Subsystem = 5,
}
