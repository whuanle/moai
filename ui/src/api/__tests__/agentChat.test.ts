import { describe, expect, it, vi } from 'vitest'
import { runAppChat, type AgentClientTool } from '@/api/agentChat'
import type { HttpAgent } from '@ag-ui/client'

/** 用假 agent 驱动 AG-UI 订阅回调，验证多段文本按 messageId 累积而非互相覆盖 */
function fakeAgent(script: (subscriber: Record<string, (p: unknown) => void>) => void) {
  return {
    setMessages: vi.fn(),
    runAgent: vi.fn(async (_params: unknown, subscriber: Record<string, (p: unknown) => void>) => {
      script(subscriber)
    }),
  } as unknown as HttpAgent
}

/** 脚本化多轮 run：每轮 runAgent 依次取 scripts 中的回放函数（越界时复用最后一个） */
function fakeMultiRoundAgent(scripts: Array<(subscriber: Record<string, (p: unknown) => void>) => void>) {
  let round = 0
  return {
    setMessages: vi.fn(),
    runAgent: vi.fn(async (params: unknown, subscriber: Record<string, (p: unknown) => void>) => {
      scripts[Math.min(round, scripts.length - 1)](subscriber)
      round += 1
      return { params }
    }),
  } as unknown as HttpAgent
}

describe('runAppChat', () => {
  it('单段文本逐步累积为完整回复', async () => {
    const onDelta = vi.fn()
    const agent = fakeAgent((subscriber) => {
      subscriber.onTextMessageStartEvent({ event: { messageId: 'm1' } })
      subscriber.onTextMessageContentEvent({ event: { messageId: 'm1' }, textMessageBuffer: '你好' })
      subscriber.onTextMessageContentEvent({ event: { messageId: 'm1' }, textMessageBuffer: '你好，世界' })
      subscriber.onTextMessageEndEvent({ event: { messageId: 'm1' }, textMessageBuffer: '你好，世界' })
    })

    await runAppChat(agent, 'hi', { onDelta })

    expect(onDelta).toHaveBeenLastCalledWith('你好，世界')
  })

  it('多段文本（文本→工具→文本）拼接而非丢弃前段', async () => {
    const onDelta = vi.fn()
    const onToolCall = vi.fn()
    const agent = fakeAgent((subscriber) => {
      subscriber.onTextMessageStartEvent({ event: { messageId: 'm1' } })
      subscriber.onTextMessageContentEvent({ event: { messageId: 'm1' }, textMessageBuffer: '我先查一下。' })
      subscriber.onTextMessageEndEvent({ event: { messageId: 'm1' }, textMessageBuffer: '我先查一下。' })
      subscriber.onToolCallStartEvent({ event: { toolCallName: 'search_knowledge_base' } })
      subscriber.onTextMessageStartEvent({ event: { messageId: 'm2' } })
      subscriber.onTextMessageContentEvent({ event: { messageId: 'm2' }, textMessageBuffer: '答案如下。' })
      subscriber.onTextMessageEndEvent({ event: { messageId: 'm2' }, textMessageBuffer: '答案如下。' })
    })

    await runAppChat(agent, 'hi', { onDelta, onToolCall })

    expect(onDelta).toHaveBeenLastCalledWith('我先查一下。答案如下。')
    expect(onToolCall).toHaveBeenCalledWith({ id: undefined, name: 'search_knowledge_base' })
  })

  it('call_tool 参数流结束时回调解析后的完整参数（含真实工具名）', async () => {
    const onToolCallEnd = vi.fn()
    const agent = fakeAgent((subscriber) => {
      subscriber.onToolCallStartEvent({ event: { toolCallId: 'tc-1', toolCallName: 'call_tool' } })
      subscriber.onToolCallEndEvent({
        event: { toolCallId: 'tc-1', toolCallName: 'call_tool' },
        toolCallName: 'call_tool',
        toolCallArgs: { toolName: 'sandbox_run_code', argumentsJson: '{"language":"python"}' },
      })
    })

    await runAppChat(agent, 'hi', { onToolCallEnd })

    expect(onToolCallEnd).toHaveBeenCalledWith({
      id: 'tc-1',
      name: 'call_tool',
      args: { toolName: 'sandbox_run_code', argumentsJson: '{"language":"python"}' },
    })
  })

  it('仅发送本轮用户消息（历史由服务端管理）', async () => {
    const agent = fakeAgent(() => {})
    await runAppChat(agent, '本轮问题', { onDelta: vi.fn() })

    const setMessages = agent.setMessages as unknown as ReturnType<typeof vi.fn>
    expect(setMessages).toHaveBeenCalledTimes(1)
    const messages = setMessages.mock.calls[0][0]
    expect(messages).toHaveLength(1)
    expect(messages[0]).toMatchObject({ role: 'user', content: '本轮问题' })
  })
})

describe('runAppChat 客户端工具', () => {
  /** 造一个客户端工具定义（执行器每用例独立，避免调用计数串扰） */
  function pageTool(overrides?: Partial<AgentClientTool>): AgentClientTool {
    return {
      name: 'get_page_context',
      description: '读取当前页面数据',
      parameters: { type: 'object', properties: { section: { type: 'string' } } },
      execute: async () => ({ total: 7 }),
      ...overrides,
    }
  }

  /** 回放一轮「模型调用客户端工具」事件 */
  function emitClientToolCall(subscriber: Record<string, (p: unknown) => void>, args: Record<string, unknown> = {}) {
    subscriber.onToolCallStartEvent({ event: { toolCallId: 'tc-1', toolCallName: 'get_page_context' } })
    subscriber.onToolCallEndEvent({
      event: { toolCallId: 'tc-1', toolCallName: 'get_page_context' },
      toolCallName: 'get_page_context',
      toolCallArgs: args,
    })
  }

  /** 正常收尾：一轮 run 以 RUN_FINISHED 结束（客户端工具调用轮也会正常结束） */
  function emitRunFinished(subscriber: Record<string, (p: unknown) => void>) {
    subscriber.onRunFinishedEvent({ event: {} })
  }

  it('工具定义随请求透传且 execute 被剥离，未调用时正常收尾', async () => {
    const onDone = vi.fn()
    const agent = fakeAgent(emitRunFinished)

    await runAppChat(agent, 'hi', { onDone }, { clientTools: [pageTool()] })

    const runAgent = agent.runAgent as unknown as ReturnType<typeof vi.fn>
    const params = runAgent.mock.calls[0][0]
    expect(params.tools).toEqual([
      {
        name: 'get_page_context',
        description: '读取当前页面数据',
        parameters: { type: 'object', properties: { section: { type: 'string' } } },
      },
    ])
    expect(JSON.stringify(params)).not.toContain('execute')
    expect(runAgent).toHaveBeenCalledTimes(1)
    expect(onDone).toHaveBeenCalledTimes(1)
  })

  it('模型调用客户端工具后执行并增量回传结果续轮', async () => {
    const execute = vi.fn(async (args: Record<string, unknown>) => ({ total: 7, args }))
    const onClientToolResult = vi.fn()
    const onDone = vi.fn()
    const agent = fakeMultiRoundAgent([
      (subscriber) => {
        emitClientToolCall(subscriber, { section: 'orders' })
        emitRunFinished(subscriber)
      },
      (subscriber) => {
        subscriber.onTextMessageStartEvent({ event: { messageId: 'm1' } })
        subscriber.onTextMessageContentEvent({ event: { messageId: 'm1' }, textMessageBuffer: '共 7 条' })
        subscriber.onTextMessageEndEvent({ event: { messageId: 'm1' }, textMessageBuffer: '共 7 条' })
        emitRunFinished(subscriber)
      },
    ])
    const runAgent = agent.runAgent as unknown as ReturnType<typeof vi.fn>

    await runAppChat(
      agent,
      '查一下',
      { onClientToolResult, onDone },
      { clientTools: [pageTool({ execute })] },
    )

    expect(execute).toHaveBeenCalledWith({ section: 'orders' })
    expect(onClientToolResult).toHaveBeenCalledWith({
      id: 'tc-1',
      name: 'get_page_context',
      result: { total: 7, args: { section: 'orders' } },
    })
    expect(runAgent).toHaveBeenCalledTimes(2)
    // 第二轮续跑仍携带工具定义
    expect(runAgent.mock.calls[1][0].tools).toHaveLength(1)
    // 增量回传：服务端已记录本轮 user 与模型调用消息，只补工具结果
    const setMessages = agent.setMessages as unknown as ReturnType<typeof vi.fn>
    expect(setMessages).toHaveBeenCalledTimes(2)
    const delta = setMessages.mock.calls[1][0]
    expect(delta).toHaveLength(1)
    expect(delta[0]).toMatchObject({
      role: 'tool',
      toolCallId: 'tc-1',
      content: JSON.stringify({ total: 7, args: { section: 'orders' } }),
    })
    expect(onDone).toHaveBeenCalledTimes(1)
  })

  it('执行器抛错时错误序列化为 error 结果且续轮不中断', async () => {
    const execute = vi.fn(async () => {
      throw new Error('宿主页拒绝读取')
    })
    const agent = fakeMultiRoundAgent([
      (subscriber) => {
        emitClientToolCall(subscriber)
        emitRunFinished(subscriber)
      },
      (subscriber) => {
        subscriber.onTextMessageContentEvent({ event: { messageId: 'm1' }, textMessageBuffer: '抱歉，无法读取页面。' })
        emitRunFinished(subscriber)
      },
    ])
    const runAgent = agent.runAgent as unknown as ReturnType<typeof vi.fn>

    await runAppChat(agent, 'hi', {}, { clientTools: [pageTool({ execute })] })

    const setMessages = agent.setMessages as unknown as ReturnType<typeof vi.fn>
    const delta = setMessages.mock.calls[1][0]
    expect(delta[0].content).toBe(JSON.stringify({ error: '宿主页拒绝读取' }))
    expect(runAgent).toHaveBeenCalledTimes(2)
  })

  it('服务端工具（call_tool 元工具）不在注册表内，不触发续轮', async () => {
    const onDone = vi.fn()
    const agent = fakeAgent((subscriber) => {
      subscriber.onToolCallEndEvent({
        event: { toolCallId: 'tc-9', toolCallName: 'call_tool' },
        toolCallName: 'call_tool',
        toolCallArgs: { toolName: 'sandbox_run_code', argumentsJson: '{}' },
      })
      emitRunFinished(subscriber)
    })
    const runAgent = agent.runAgent as unknown as ReturnType<typeof vi.fn>

    await runAppChat(agent, 'hi', { onDone }, { clientTools: [pageTool()] })

    expect(runAgent).toHaveBeenCalledTimes(1)
    expect(onDone).toHaveBeenCalledTimes(1)
  })

  it('模型反复调用客户端工具时按轮次上限中止续轮', async () => {
    const agent = fakeMultiRoundAgent([
      (subscriber) => {
        emitClientToolCall(subscriber)
        emitRunFinished(subscriber)
      },
    ])
    const onError = vi.fn()
    const runAgent = agent.runAgent as unknown as ReturnType<typeof vi.fn>

    await runAppChat(agent, 'hi', { onError }, { clientTools: [pageTool()] })

    // 首轮 + 5 轮续轮后触顶中止
    expect(runAgent).toHaveBeenCalledTimes(6)
    expect(onError).toHaveBeenCalledWith('客户端工具调用轮次超限，已中止续轮')
  })

  it('run 出错后不再续轮且不触发 onDone', async () => {
    const onDone = vi.fn()
    const agent = fakeMultiRoundAgent([
      (subscriber) => {
        emitClientToolCall(subscriber)
        subscriber.onRunErrorEvent({ event: { message: '模型渠道不可用' } })
      },
    ])
    const onError = vi.fn()
    const runAgent = agent.runAgent as unknown as ReturnType<typeof vi.fn>

    await runAppChat(agent, 'hi', { onError, onDone }, { clientTools: [pageTool()] })

    expect(onError).toHaveBeenCalledWith('模型渠道不可用')
    expect(runAgent).toHaveBeenCalledTimes(1)
    expect(onDone).not.toHaveBeenCalled()
  })

  it('用户中止（无 RUN_FINISHED）后不执行已收集的工具、不续轮、不触发 onDone', async () => {
    const execute = vi.fn(async () => ({ ok: true }))
    const onDone = vi.fn()
    // 模拟 abortRun：工具调用事件已到但 runAgent 直接返回，无 RUN_FINISHED/RUN_ERROR
    const agent = fakeMultiRoundAgent([(subscriber) => emitClientToolCall(subscriber)])
    const runAgent = agent.runAgent as unknown as ReturnType<typeof vi.fn>

    await runAppChat(agent, 'hi', { onDone }, { clientTools: [pageTool({ execute })] })

    expect(execute).not.toHaveBeenCalled()
    expect(runAgent).toHaveBeenCalledTimes(1)
    expect(onDone).not.toHaveBeenCalled()
  })

  it('续轮期间 onDelta 交付跨轮累计正文（工具调用前正文不丢失）', async () => {
    const onDelta = vi.fn()
    const agent = fakeMultiRoundAgent([
      (subscriber) => {
        subscriber.onTextMessageStartEvent({ event: { messageId: 'm1' } })
        subscriber.onTextMessageContentEvent({ event: { messageId: 'm1' }, textMessageBuffer: '先查一下。' })
        emitClientToolCall(subscriber)
        emitRunFinished(subscriber)
      },
      (subscriber) => {
        subscriber.onTextMessageStartEvent({ event: { messageId: 'm2' } })
        subscriber.onTextMessageContentEvent({ event: { messageId: 'm2' }, textMessageBuffer: '结果是 7。' })
        emitRunFinished(subscriber)
      },
    ])

    await runAppChat(agent, 'hi', { onDelta }, { clientTools: [pageTool()] })

    // 续轮文本与工具调用前文本以多段形式拼接交付（按 messageId 累积）
    expect(onDelta).toHaveBeenLastCalledWith('先查一下。结果是 7。')
  })
})
