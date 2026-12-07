// AG-UI 客户端工具（前端注册 tool）E2E（场景 @AP-S163~S168，映射见 docs/app/tdd.md）
// 用法：node local-dev/agui-client-tool-e2e.mjs [baseUrl]（默认 http://127.0.0.1:5000，可用 APP_BASE 覆盖）
// 前置：后端运行中。脚本扮演「前端」：注册客户端工具定义 → 收 TOOL_CALL_* 事件 → 本端执行 →
// 结果消息增量回传续轮（与 ui/src/api/agentChat.ts 续轮循环同契约，见 docs/protocol/agui.md）。
// 内置本地 OpenAI 兼容桩模型（检查 tools 数组与 role:tool 消息并回显），零真实依赖。
import crypto from 'node:crypto'
import http from 'node:http'

const BASE = process.env.APP_BASE ?? process.argv[2] ?? 'http://127.0.0.1:5000'
let PASS = 0, FAIL = 0
const check = (name, cond, detail = '') => {
  if (cond) { PASS++; console.log(`PASS | ${name}`) }
  else { FAIL++; console.log(`FAIL | ${name} ${detail ? '— ' + detail : ''}`) }
}

let RSA_KEY = ''
const rsa = (plain) => {
  const key = crypto.createPublicKey({ key: Buffer.from(RSA_KEY, 'base64'), format: 'der', type: 'spki' })
  return crypto.publicEncrypt({ key, padding: crypto.constants.RSA_PKCS1_PADDING }, Buffer.from(plain, 'utf8')).toString('base64')
}
async function api(method, path, { token, body } = {}) {
  const headers = {}
  if (body !== undefined) headers['Content-Type'] = 'application/json'
  if (token) headers['Authorization'] = `Bearer ${token}`
  const res = await fetch(BASE + path, { method, headers, body: body === undefined ? undefined : JSON.stringify(body) })
  const text = await res.text()
  let json = null
  try { json = JSON.parse(text) } catch { /* 非 JSON */ }
  return { status: res.status, json, text }
}

const TS = Date.now().toString().slice(-8)
const isGuid = (v) => typeof v === 'string' && /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(v)

// ===== 客户端工具定义（与 ui/src/api/agentChat.ts AgentClientTool 上传形态一致） =====
const CLIENT_TOOL = 'get_page_context'
const TOOL_DEF = {
  name: CLIENT_TOOL,
  description: '读取当前页面数据',
  parameters: { type: 'object', properties: { section: { type: 'string' } } },
}

// ===== 本地 OpenAI 兼容桩模型 =====
// 行为：请求 tools 含客户端工具且尚无 role:tool 消息 → 对该工具发原生 function call；
// 已有工具结果 → 回显全部结果内容（LOOP2 模式下第一次结果后再次发起调用，验证连续续轮）。
// 记录每次请求的 tools 与 messages，供历史不重复断言。
const modelRequests = []
function createStub() {
  const stub = http.createServer((req, res) => {
    let body = ''
    req.on('data', (chunk) => { body += chunk })
    req.on('end', () => {
      let payload = {}
      try { payload = JSON.parse(body || '{}') } catch { /* 按无指令处理 */ }
      const toolNames = (payload.tools ?? []).map((t) => t?.function?.name ?? t?.name ?? '').filter(Boolean)
      const messages = payload.messages ?? []
      modelRequests.push({ toolNames, messages })
      const toolMsgs = messages.filter((m) => m.role === 'tool')
      const base = { id: 'chatcmpl-agui-stub', object: 'chat.completion.chunk', created: Math.floor(Date.now() / 1000), model: payload.model ?? 'agui-stub' }
      const send = (obj) => res.write('data: ' + JSON.stringify(obj) + '\n\n')
      res.writeHead(200, { 'Content-Type': 'text/event-stream' })
      const loopMode = messages.some((m) => m.role === 'user' && String(m.content ?? '').includes('LOOP2'))
      let finish = null
      let content = null
      let fnArgs = null
      // 真实模型只会调用声明过的工具：桩仅在 tools 含客户端工具时发起调用
      const declared = toolNames.includes(CLIENT_TOOL)
      if (declared && toolMsgs.length > 0 && (!loopMode || toolMsgs.length >= 2)) {
        // 有工具结果（且 LOOP2 已集齐两次）→ 文本回答
        content = '工具结果:' + toolMsgs.map((m) => String(m.content ?? '')).join('|')
        finish = 'stop'
      } else if (declared) {
        // 无工具结果（或 LOOP2 仅一次结果）→ 调用客户端工具
        const step = toolMsgs.length + 1
        fnArgs = JSON.stringify(loopMode ? { step } : { section: 'orders' })
        finish = 'tool_calls'
      } else {
        // 未声明客户端工具 → 直接文本回答（回归基线）
        content = '直接回答:无工具模式'
        finish = 'stop'
      }
      if (content !== null) {
        send({ ...base, choices: [{ index: 0, delta: { role: 'assistant', content }, finish_reason: null }] })
        send({ ...base, choices: [{ index: 0, delta: {}, finish_reason: finish }] })
      } else {
        send({ ...base, choices: [{ index: 0, delta: { role: 'assistant', content: null, tool_calls: [{ index: 0, id: `call_stub_${toolMsgs.length + 1}`, type: 'function', function: { name: CLIENT_TOOL, arguments: fnArgs } }] }, finish_reason: null }] })
        send({ ...base, choices: [{ index: 0, delta: {}, finish_reason: 'tool_calls' }] })
      }
      res.write('data: [DONE]\n\n')
      res.end()
    })
  })
  return new Promise((resolve) => stub.listen(0, '127.0.0.1', () => resolve(stub)))
}

// ===== AG-UI SSE 原始请求（真实协议体） =====
async function runOnce(path, headers, threadId, messages, tools) {
  const res = await fetch(`${BASE}${path}`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', ...headers },
    body: JSON.stringify({
      threadId,
      runId: crypto.randomUUID(),
      state: {},
      messages,
      tools,
      context: [],
      forwardedProps: {},
    }),
  })
  const raw = await res.text()
  const events = raw.split('\n')
    .filter((l) => l.startsWith('data:'))
    .map((l) => { try { return JSON.parse(l.slice(5).trim()) } catch { return null } })
    .filter(Boolean)
  return { status: res.status, events }
}

/** 从事件流按序聚合工具调用（START 定名 → ARGS 累积 → END 定稿） */
function collectToolCalls(events) {
  const open = new Map()
  const done = []
  for (const e of events) {
    if (e.type === 'TOOL_CALL_START') open.set(e.toolCallId, { id: e.toolCallId, name: e.toolCallName, argsRaw: '' })
    else if (e.type === 'TOOL_CALL_ARGS' && open.has(e.toolCallId)) open.get(e.toolCallId).argsRaw += (e.delta ?? '')
    else if (e.type === 'TOOL_CALL_END' && open.has(e.toolCallId)) {
      const call = open.get(e.toolCallId)
      try { call.args = JSON.parse(call.argsRaw || '{}') } catch { call.args = {} }
      done.push(call)
    }
  }
  return done
}
const textOf = (events) => events
  .filter((e) => e.type === 'TEXT_MESSAGE_CONTENT' && typeof e.delta === 'string')
  .map((e) => e.delta)
  .join('')

/**
 * 扮演前端的客户端工具续轮循环（契约与 ui/src/api/agentChat.ts runAppChat 一致）：
 * 注册工具定义 → 每轮 run 收集客户端工具调用 → 本端执行 → 仅回传工具结果消息增量（服务端权威
 * 历史已含 user 与模型调用）→ 模型续轮，直到无待执行工具或达上限。
 */
async function clientToolLoop(path, headers, threadId, userText, exec) {
  let messages = [{ id: crypto.randomUUID(), role: 'user', content: userText }]
  let allEvents = []
  let lastStatus = 0
  let executed = []
  for (let round = 0; round < 6; round++) {
    const { status, events } = await runOnce(path, headers, threadId, messages, [TOOL_DEF])
    lastStatus = status
    allEvents = allEvents.concat(events)
    if (status !== 200) return { status, events: allEvents, executed }
    const calls = collectToolCalls(events).filter((c) => c.name === CLIENT_TOOL)
    if (calls.length === 0) break
    messages = calls.map((c) => {
      const result = exec(c.args ?? {})
      executed.push({ args: c.args, result })
      return { id: crypto.randomUUID(), role: 'tool', toolCallId: c.id, content: JSON.stringify(result) }
    })
  }
  return { status: lastStatus, events: allEvents, reply: textOf(allEvents), executed, runError: allEvents.find((e) => e.type === 'RUN_ERROR')?.message ?? null }
}

async function main() {
  const si = await api('GET', '/api/common/serverinfo')
  RSA_KEY = si.json.rsaPublic
  const owner = await mkuser('ao')

  // 桩模型（admin 建，授权给团队）
  const adminLogin = await api('POST', '/api/auth/login', { body: { userName: 'admin', password: rsa('abcd123456') } })
  const adminToken = adminLogin.json?.accessToken ?? ''
  if (!adminToken) throw new Error('需要 admin/abcd123456 种子账号')

  const TID = Number((await api('POST', '/api/team', { token: owner.token, body: { name: `agui-tool-${TS}` } })).json.value)
  const stub = await createStub()
  const stubPort = stub.address().port

  const chName = `agui-tool渠道-${TS}`
  const modelName = `agui-tool-chat-${TS}`
  await api('POST', '/api/ai/channel', { token: adminToken, body: { providerKey: 'openai', name: chName, protocolFamily: 'openaiChatCompletions', baseUrl: `http://127.0.0.1:${stubPort}/v1`, apiKey: 'agui-stub-key', enabled: true, description: 'agui-client-tool 桩渠道' } })
  const channels = await api('GET', '/api/ai/channel', { token: adminToken })
  const CH_ID = (channels.json?.items ?? []).find((c) => c.name === chName)?.id ?? ''
  await api('POST', '/api/ai/model', { token: adminToken, body: { channelId: CH_ID, meta: { modelId: modelName, name: modelName, modelKind: 'conversation', description: 'agui-client-tool 桩模型' }, enabled: true, isPublic: false } })
  const models = await api('GET', `/api/ai/model?channelId=${CH_ID}`, { token: adminToken })
  const MODEL_ID = String((models.json?.items ?? []).find((m) => m.name === modelName)?.id ?? '')
  const cur = await api('GET', `/api/ai/model/${MODEL_ID}/authorization`, { token: adminToken })
  const teamIds = [...new Set([...(cur.json?.items ?? []).map((i) => Number(i.teamId)), TID])]
  check('SET-a 桩模型授权团队 200', (await api('PUT', `/api/ai/model/${MODEL_ID}/authorization`, { token: adminToken, body: { teamIds } })).status === 200)

  // 内部应用 + 外部应用（均绑桩模型并发布）
  const mkApp = async (name, isExternal) => {
    const c = await api('POST', '/api/app', { token: owner.token, body: { teamId: TID, name, appType: 'agent', ...(isExternal ? { isExternal: true } : {}) } })
    const appId = String(c.json?.value ?? '')
    const cfg = await api('PUT', `/api/app/${appId}/agent-config`, { token: owner.token, body: { prompt: '你可以调用页面工具', wikiIds: [], plugins: [], modelId: MODEL_ID } })
    const pub = await api('POST', `/api/app/${appId}/publish`, { token: owner.token })
    return { appId, ok: c.status === 200 && cfg.status === 200 && pub.status === 200 }
  }
  const inner = await mkApp(`agui内部_${TS}`, false)
  const outer = await mkApp(`agui外部_${TS}`, true)
  check('SET-b 内部应用建配发布 200', inner.ok && isGuid(inner.appId))
  check('SET-c 外部应用建配发布 200', outer.ok && isGuid(outer.appId))

  // ===== AGUI-01 站内端点闭环：注册工具 → 事件下发 → 本端执行 → 结果回传续轮 =====
  check('AGUI-00a 无 token 对话 401', (await runOnce(`/api/agent/${inner.appId}/chat`, {}, crypto.randomUUID(), [], [])).status === 401)

  const sess1 = await api('POST', `/api/app/${inner.appId}/session`, { token: owner.token, body: { title: 'agui-loop' } })
  const SID1 = String(sess1.json?.value ?? '')
  check('AGUI-00b 创建站内会话 200', sess1.status === 200 && isGuid(SID1))

  const execLog = []
  const loop1 = await clientToolLoop(`/api/agent/${inner.appId}/chat`, { Authorization: `Bearer ${owner.token}` }, SID1, '看下页面数据', (args) => {
    const result = { page: '工单列表', rows: 42, args }
    execLog.push(result)
    return result
  })
  const run1 = modelRequests.find((r) => r.messages.some((m) => m.role === 'user')) ?? { toolNames: [] }
  check('AGUI-01a 工具定义随请求透传到模型', run1.toolNames.includes(CLIENT_TOOL), `tools=${JSON.stringify(run1.toolNames)}`)
  check('AGUI-01b 模型调用经 TOOL_CALL 事件下发真实工具名', loop1.events.some((e) => e.type === 'TOOL_CALL_START' && e.toolCallName === CLIENT_TOOL))
  check('AGUI-01c 前端执行器被调且最终回复含回显结果', loop1.executed.length === 1 && loop1.reply.includes('工具结果:') && loop1.reply.includes('42') && !loop1.runError,
    `executed=${loop1.executed.length} reply=${loop1.reply.slice(0, 160)} err=${loop1.runError}`)
  // 每轮 run（含客户端工具调用轮）都以 RUN_FINISHED 正常收尾——前端续轮循环以该事件为「可继续」门控，
  // 出错（RUN_ERROR）与用户中止（无收尾事件）均不再执行/续轮（契约见 docs/protocol/agui.md §4）
  const runFinishedCount = loop1.events.filter((e) => e.type === 'RUN_FINISHED').length
  check('AGUI-01d 客户端工具轮与续轮均以 RUN_FINISHED 收尾', runFinishedCount >= 2 && !loop1.events.some((e) => e.type === 'RUN_ERROR'),
    `runFinished=${runFinishedCount}`)

  // ===== AGUI-02 历史不重复：续轮模型请求恰好一条工具结果、一条用户消息，且含模型的调用记录 =====
  const run2 = modelRequests.filter((r) => r.messages.some((m) => m.role === 'tool'))[0]
  const run2User = run2 ? run2.messages.filter((m) => m.role === 'user') : []
  const run2Tool = run2 ? run2.messages.filter((m) => m.role === 'tool') : []
  const run2Call = run2 ? run2.messages.filter((m) => m.role === 'assistant' && JSON.stringify(m).includes(CLIENT_TOOL)) : []
  check('AGUI-02a 续轮模型请求恰好一条 role:tool 结果', run2Tool.length === 1, `count=${run2Tool.length}`)
  check('AGUI-02b 续轮模型请求用户消息不重复', run2User.length === 1, `count=${run2User.length}`)
  check('AGUI-02c 服务端历史含模型客户端工具调用记录', run2Call.length >= 1)
  check('AGUI-02d 工具结果 tool_call_id 对齐调用 id', run2Tool[0]?.tool_call_id === 'call_stub_1', `tool_call_id=${run2Tool[0]?.tool_call_id}`)

  // ===== AGUI-03 外部面闭环：匿名 token → /api/teamres/agent 对话同闭环 =====
  const anonTok = await api('POST', '/api/teamres/token', { body: { appId: outer.appId, externalUserId: `ext-${TS}` } })
  check('AGUI-03a 外部匿名换 token 200', anonTok.status === 200 && Boolean(anonTok.json?.accessToken))
  const esess = await api('POST', `/api/teamres/agent/${outer.appId}/session`, { token: anonTok.json.accessToken, body: { title: '外部工具会话' } })
  const ESID = String(esess.json?.value ?? '')
  check('AGUI-03b 外部面建会话 200', esess.status === 200 && isGuid(ESID))
  const loop3 = await clientToolLoop(`/api/teamres/agent/${outer.appId}/chat`, { Authorization: `Bearer ${anonTok.json.accessToken}` }, ESID, '看下页面数据', () => ({ source: 'external', rows: 7 }))
  check('AGUI-03c 外部面客户端工具闭环回复含回显', loop3.reply.includes('工具结果:') && loop3.reply.includes('external') && !loop3.runError,
    `reply=${loop3.reply.slice(0, 160)} err=${loop3.runError}`)

  // ===== AGUI-04 客户端工具与 ui_ 展示工具共存：开关头打开时两类定义同达模型 =====
  const sess4 = await api('POST', `/api/app/${inner.appId}/session`, { token: owner.token, body: { title: 'agui-ui' } })
  const SID4 = String(sess4.json?.value ?? '')
  const before = modelRequests.length
  const loop4 = await clientToolLoop(`/api/agent/${inner.appId}/chat`, { Authorization: `Bearer ${owner.token}`, 'X-Moai-Ui-Tools': '1' }, SID4, '看下页面数据', () => ({ page: '共存', rows: 1 }))
  const run4 = modelRequests[before] ?? { toolNames: [] }
  check('AGUI-04a ui_ 展示工具与客户端工具定义同达模型', run4.toolNames.includes(CLIENT_TOOL) && run4.toolNames.some((n) => n.startsWith('ui_')),
    `tools=${JSON.stringify(run4.toolNames.slice(0, 8))}`)
  check('AGUI-04b 共存模式下客户端工具闭环仍通', loop4.reply.includes('工具结果:') && !loop4.runError, `reply=${loop4.reply.slice(0, 120)} err=${loop4.runError}`)

  // ===== AGUI-05 回归：不注册工具时行为不变（无 tools → 模型直接文本回答） =====
  const sess5 = await api('POST', `/api/app/${inner.appId}/session`, { token: owner.token, body: { title: 'agui-plain' } })
  const SID5 = String(sess5.json?.value ?? '')
  const plain = await runOnce(`/api/agent/${inner.appId}/chat`, { Authorization: `Bearer ${owner.token}` }, SID5,
    [{ id: crypto.randomUUID(), role: 'user', content: '直接回答' }], [])
  check('AGUI-05a 无工具时模型直接文本回复', plain.status === 200 && textOf(plain.events).includes('直接回答:无工具模式')
    && !plain.events.some((e) => e.type === 'TOOL_CALL_START'),
    `reply=${textOf(plain.events).slice(0, 120)}`)
  const plainReq = modelRequests[modelRequests.length - 1]
  check('AGUI-05b 未注册时不携带客户端工具定义', !plainReq.toolNames.includes(CLIENT_TOOL), `tools=${JSON.stringify(plainReq.toolNames.slice(0, 8))}`)

  // ===== AGUI-06 连续两轮客户端工具：结果后模型再次调用，续轮循环正确终止 =====
  const sess6 = await api('POST', `/api/app/${inner.appId}/session`, { token: owner.token, body: { title: 'agui-loop2' } })
  const SID6 = String(sess6.json?.value ?? '')
  const before6 = modelRequests.length
  const loop6 = await clientToolLoop(`/api/agent/${inner.appId}/chat`, { Authorization: `Bearer ${owner.token}` }, SID6, 'LOOP2 连续查询', (args) => ({ step: args.step, data: `第${args.step}步数据` }))
  const modelRuns6 = modelRequests.slice(before6)
  check('AGUI-06a 连续两轮调用共发起三轮模型请求', modelRuns6.length === 3, `runs=${modelRuns6.length}`)
  check('AGUI-06b 第三轮请求携带两条工具结果消息', modelRuns6[2]?.messages.filter((m) => m.role === 'tool').length === 2,
    `toolMsgs=${modelRuns6[2]?.messages.filter((m) => m.role === 'tool').length}`)
  check('AGUI-06c 前端执行器执行两次且续轮收敛为最终回答', loop6.executed.length === 2 && loop6.reply.includes('工具结果:') && !loop6.runError,
    `executed=${loop6.executed.length} reply=${loop6.reply.slice(0, 160)}`)
  // 诊断输出：MAF 会话历史回放的上一轮工具结果内容保真度（已观察：第 3 轮里第 1 轮结果内容可能为空串，
  // 属 AGUI 会话序列化的已知保真度缺口，见 docs/app/sdd.md 已知问题；不影响续轮闭环收敛）
  const run3ToolContents = (modelRuns6[2]?.messages ?? []).filter((m) => m.role === 'tool').map((m) => String(m.content ?? ''))
  console.log(`INFO | 第3轮模型收到的工具结果内容: ${JSON.stringify(run3ToolContents).slice(0, 300)}`)

  stub.close()
  console.log(`\nAGUI 客户端工具 E2E：PASS ${PASS} / FAIL ${FAIL}`)
  process.exit(FAIL > 0 ? 1 : 0)
}

async function mkuser(p) {
  const name = `${p}${TS}${Math.floor(Math.random() * 90 + 10)}`
  const r = await api('POST', '/api/auth/register', { body: { userName: name, email: `${name}@test.local`, nickName: name, phone: `15${TS}${Math.floor(Math.random() * 90 + 10)}`.slice(0, 11), password: rsa('Test1234') } })
  if (r.status !== 200) throw new Error(`注册 ${name} 失败: ${r.status} ${r.text.slice(0, 160)}`)
  const l = await api('POST', '/api/auth/login', { body: { userName: name, password: rsa('Test1234') } })
  return { name, userId: Number(l.json.userId), token: l.json.accessToken }
}

main().catch((e) => { console.error('E2E 异常:', e); process.exit(1) })
