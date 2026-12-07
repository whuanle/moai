import { HttpAgent } from '@ag-ui/client'
import type { Message } from '@ag-ui/core'
import { Env } from '@/config/env'
import { useAppStore } from '@/store/app'

/** 工具审批模式：auto=自动执行；approval=重要工具挂起等待人工批准（与后端契约一致） */
export type ToolApprovalMode = 'auto' | 'approval'

/** AG-UI 工具调用信息：name 为元工具名（call_tool），args 为解析后的参数对象 */
export interface AgentToolCallInfo {
  id: string
  name: string
  args?: Record<string, unknown>
}

/** AG-UI 自定义事件名：流程应用执行过程（后端 WorkflowProgressContent 映射） */
export const WORKFLOW_CHAT_EVENT_NAME = 'moai.workflow'

/** AG-UI 自定义事件名：子智能体派发过程（后端 SubAgentChatStreamContract 映射，经派发器旁路合并注入） */
export const SUBAGENT_CHAT_EVENT_NAME = 'moai.subagent'

/** 流程应用执行过程事件负载（与后端 WorkflowAppChatClient 映射契约一致） */
export interface WorkflowChatEventPayload {
  event: 'started' | 'node' | 'suspended' | 'completed'
  /** started 事件：流程实例 id */
  instanceId?: string
  nodeKey?: string
  nodeName?: string
  nodeType?: string
  nodeState?: 'pending' | 'running' | 'completed' | 'failed' | 'skipped'
  errorMessage?: string | null
  elapsedMilliseconds?: number | null
  attempt?: number
  /** suspended 事件：挂起原因 */
  message?: string
}

/** 子智能体派发过程事件负载（与后端 SubAgentChatEvent 契约一致，camelCase；kind 为枚举 camelCase 字符串） */
export interface SubAgentChatEventPayload {
  kind: 'started' | 'text' | 'toolCall' | 'toolResult' | 'completed' | 'timeout' | 'failed'
  /** 一次派发的追踪 id（同轮多次派发各自独立） */
  traceId: string
  /** 子智能体 key（具名派发为 team_agent.subs 项 key；通用子代理固定 general） */
  agentKey: string
  agentName: string
  /** text 事件：正文增量 */
  text?: string
  /** tool_call / tool_result 事件：工具名（call_tool 已解析为内层真实工具名） */
  toolName?: string
  /** tool_result 事件：结果摘要（截断） */
  result?: string
  /** completed/timeout/failed 事件：结束文本（结论/部分结果/错误） */
  finalText?: string
  elapsedMilliseconds?: number
}

/**
 * AG-UI 对话回调：流式增量、工具调用（含解析后参数）、流程执行过程、结束与错误。
 * 服务端以 threadId 作为会话 id，历史由服务端管理，因此每轮只发送最新用户消息。
 */
export interface AgentChatHandlers {
  onDelta?: (text: string) => void
  /** 工具调用开始（此时参数未必完整）：id 用于流式占位卡与参数流结束后的更新去重 */
  onToolCall?: (info: { id: string; name: string }) => void
  /** 工具调用参数流结束：args 为完整解析对象（call_tool 时含真实 toolName/argumentsJson） */
  onToolCallEnd?: (info: AgentToolCallInfo) => void
  /** 流程应用执行过程事件（仅流程应用产生；Agent 应用对话不触发） */
  onWorkflowEvent?: (evt: WorkflowChatEventPayload) => void
  /** 子智能体派发过程事件（开启子代理协作且派发时产生，实时嵌套活动卡数据源） */
  onSubAgentEvent?: (evt: SubAgentChatEventPayload) => void
  /** 客户端工具执行完成（结果已回传模型续轮；含未注册执行器与抛错序列化的兜底结果） */
  onClientToolResult?: (info: { id: string; name: string; result: unknown }) => void
  /** 全部轮次正常结束（含客户端工具续轮全部完成；run 出错由 onError 报告、用户中止保留现场，均不触发） */
  onDone?: () => void
  onError?: (message: string) => void
}

/**
 * 客户端工具：前端注册、前端执行。定义（name/description/parameters）随对话请求透传给模型
 * （execute 剥离不上传），模型发起调用后经 TOOL_CALL_* 事件下发到本端执行，
 * 结果消息增量回传后续轮作答（闭环契约见 docs/protocol/agui.md）。
 */
export interface AgentClientTool {
  name: string
  description: string
  /** 参数 JSON Schema（省略视为无参） */
  parameters?: Record<string, unknown>
  /** 前端执行器：抛错时错误序列化为 { error } 回传模型，不中断对话 */
  execute: (args: Record<string, unknown>) => unknown | Promise<unknown>
}

/** 构建指向应用对话 AG-UI 端点（/api/agent/{appId}/chat，SSE）的客户端，threadId 即会话 id */
export function createAppChatAgent(
  appId: string,
  threadId: string,
  options?: { toolApprovalMode?: ToolApprovalMode; workflowDraft?: boolean; uiTools?: boolean; modelId?: string | null; teamAgentId?: string | null },
): HttpAgent {
  const token = useAppStore.getState().userInfo?.accessToken
  const url = `${Env.serverUrl}/api/agent/${appId}/chat`

  return new HttpAgent({
    url,
    threadId,
    headers: {
      ...(token ? { Authorization: `Bearer ${token}` } : {}),
      // 审批模式随每轮对话请求下发（未携带时后端按 auto 处理）
      'X-Moai-Tool-Approval': options?.toolApprovalMode ?? 'auto',
      // 流程应用「调试」Tab 携带：按最新草稿执行（免发布，仅团队管理员；未携带按已发布快照）
      ...(options?.workflowDraft ? { 'X-Moai-Workflow-Draft': '1' } : {}),
      // 前端展示工具（ui_ 前缀，侧边栏渲染）：默认启用；嵌入组件未适配侧边栏前不携带即关闭
      ...(options?.uiTools !== false ? { 'X-Moai-Ui-Tools': '1' } : {}),
      // 用户所选对话模型随每轮下发（ai_model.id uuid）：后端校验须在应用可选列表内且团队可用，否则回退默认模型
      ...(options?.modelId ? { 'X-Moai-Model-Id': options.modelId } : {}),
      // 用户所选团队智能体随每轮下发（team_agent.id uuid）：后端校验须在应用绑定列表内，否则回退默认智能体
      ...(options?.teamAgentId ? { 'X-Moai-Team-Agent-Id': options.teamAgentId } : {}),
    },
  })
}

/** 客户端工具续轮上限：防止模型反复发起调用形成死循环 */
const MAX_CLIENT_TOOL_ROUNDS = 5

/**
 * 发送一轮用户消息并消费 AG-UI 事件流。
 * 携带 clientTools 时启用客户端工具续轮循环：一轮 run 以客户端工具调用收尾（服务端不执行此类工具，
 * run 正常结束）后在本端逐个运行执行器，结果消息增量回传（服务端权威历史已含本轮 user 与模型调用
 * 消息，全量回传会重复落历史），模型带结果续轮作答；call_tool 元工具、ui_ 前缀展示工具与 subagent
 * 派发工具属服务端工具，不在注册表内不触发续轮。
 */
export async function runAppChat(
  agent: HttpAgent,
  text: string,
  handlers: AgentChatHandlers,
  options?: { clientTools?: AgentClientTool[] },
): Promise<void> {
  const clientTools = options?.clientTools ?? []
  const executors = new Map(clientTools.map((tool) => [tool.name, tool.execute]))
  // 上传给模型的纯定义（execute 剥离不上传；description 为协议必填字段）
  const toolDefs = clientTools.map((tool) => ({
    name: tool.name,
    description: tool.description,
    ...(tool.parameters ? { parameters: tool.parameters } : {}),
  }))

  agent.setMessages([{ id: crypto.randomUUID(), role: 'user', content: text }])

  // textMessageBuffer 是「按 messageId」的缓冲：模型一轮内可能产出多段文本
  // （文本 → 工具调用 → 文本），必须按 messageId 累积再拼接，否则只会显示最后一段。
  const segments = new Map<string, string>()
  const emit = () => handlers.onDelta?.([...segments.values()].join(''))

  for (let round = 0; ; round++) {
    // segments 跨轮不清空：续轮事件按新 messageId 入桶，onDelta 始终交付「工具调用前正文 + 续轮正文」的累计视图
    const roundResult = await runAgentRound(agent, toolDefs, handlers, emit, segments)
    // run 出错（已由 onError 报告）或用户中止（abortRun 后 runAgent 直接返回，无 RUN_FINISHED）：
    // 不执行已收集的调用、不续轮、不触发 onDone
    if (!roundResult.finished) return
    if (roundResult.pending.length === 0) {
      handlers.onDone?.()
      return
    }
    if (round >= MAX_CLIENT_TOOL_ROUNDS) {
      handlers.onError?.('客户端工具调用轮次超限，已中止续轮')
      return
    }
    agent.setMessages(await runClientTools(roundResult.pending, executors, handlers))
  }
}

/** 逐个运行客户端工具执行器并构造增量回传的工具结果消息（服务端已记录本轮 user 与模型调用，只补结果） */
async function runClientTools(
  calls: AgentToolCallInfo[],
  executors: Map<string, AgentClientTool['execute']>,
  handlers: AgentChatHandlers,
): Promise<Message[]> {
  const toolMessages: Message[] = []
  for (const call of calls) {
    const invoke = executors.get(call.name)
    let result: unknown
    try {
      result = invoke ? await invoke(call.args ?? {}) : { error: '该工具未注册前端执行器', tool: call.name }
    } catch (error) {
      result = { error: error instanceof Error ? error.message : String(error) }
    }
    handlers.onClientToolResult?.({ id: call.id, name: call.name, result })
    toolMessages.push({
      id: crypto.randomUUID(),
      role: 'tool',
      toolCallId: call.id,
      content: JSON.stringify(result ?? null),
    })
  }
  return toolMessages
}

/** 一轮 run 的结果：finished=收到 RUN_FINISHED（错误/中止均收不到）；pending=本轮命中的客户端工具调用（按 toolCallId 去重保序） */
interface AgentRoundResult {
  finished: boolean
  pending: AgentToolCallInfo[]
}

/** 发起一轮 AG-UI run：消费事件流转发 handlers，并收集本轮待执行的客户端工具调用 */
async function runAgentRound(
  agent: HttpAgent,
  toolDefs: Array<{ name: string; description: string; parameters?: Record<string, unknown> }>,
  handlers: AgentChatHandlers,
  emit: () => void,
  segments: Map<string, string>,
): Promise<AgentRoundResult> {
  const seen = new Set<string>()
  const pending: AgentToolCallInfo[] = []
  let finished = false
  const clientToolNames = new Set(toolDefs.map((tool) => tool.name))

  await agent.runAgent(
    toolDefs.length ? { tools: toolDefs } : {},
    {
      onTextMessageStartEvent: ({ event }) => {
        segments.set(event.messageId, '')
        emit()
      },
      onTextMessageContentEvent: ({ event, textMessageBuffer }) => {
        segments.set(event.messageId, textMessageBuffer)
        emit()
      },
      onTextMessageEndEvent: ({ event, textMessageBuffer }) => {
        segments.set(event.messageId, textMessageBuffer)
        emit()
      },
      onToolCallStartEvent: ({ event }) => handlers.onToolCall?.({ id: event.toolCallId, name: event.toolCallName }),
      onToolCallEndEvent: ({ event, toolCallName, toolCallArgs }) => {
        const info: AgentToolCallInfo = { id: event.toolCallId, name: toolCallName, args: toolCallArgs }
        handlers.onToolCallEnd?.(info)
        if (clientToolNames.has(toolCallName) && !seen.has(event.toolCallId)) {
          seen.add(event.toolCallId)
          pending.push(info)
        }
      },
      onCustomEvent: ({ event }) => {
        if (event.name === WORKFLOW_CHAT_EVENT_NAME) {
          handlers.onWorkflowEvent?.(event.value as WorkflowChatEventPayload)
        } else if (event.name === SUBAGENT_CHAT_EVENT_NAME) {
          handlers.onSubAgentEvent?.(event.value as SubAgentChatEventPayload)
        }
      },
      onRunErrorEvent: ({ event }) => handlers.onError?.(event.message),
      onRunFinishedEvent: () => {
        finished = true
      },
    },
  )
  return { finished, pending }
}

/** 中止当前对话流 */
export function abortAppChat(agent: HttpAgent): void {
  agent.abortRun()
}
