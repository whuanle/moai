// 子系统能力开放面链路 · E2E（moai 侧，@SUB-S123~S124 团队面代理段）
// 链路：内置 stub 子系统（/api/open/capabilities，RSA 验签 mesh token）→ root 登记子系统（基地址=stub，
//       指定团队授权）→ 团队成员经 MoAI 团队面查询能力（MoAI 自签 mesh token 出站 → stub 公钥验签 → 探测缓存）
// 覆盖：自签 token 出站被 stub 验签接受 / 团队可见性（授权团队可见、未授权团队不可见）/ 探测缓存口径
// 前置：moai 后端运行中（默认 :5000）。stub 在脚本内启动（随机端口），结束自动关闭。
// 用法：node local-dev/subsys-capability-e2e.mjs [moaiBase]
import crypto from 'node:crypto'
import http from 'node:http'

const BASE = process.argv[2] ?? 'http://127.0.0.1:5000'
let PASS = 0
let FAIL = 0
const check = (name, cond, detail = '') => {
  if (cond) {
    PASS++
    console.log(`PASS | ${name}`)
  } else {
    FAIL++
    console.log(`FAIL | ${name}${detail ? ' — ' + detail : ''}`)
  }
}

const api = async (m, p, { token, headers, body } = {}) => {
  const h = { ...(headers ?? {}) }
  if (body !== undefined) h['Content-Type'] = 'application/json'
  if (token) h['Authorization'] = `Bearer ${token}`
  const res = await fetch(BASE + p, { method: m, headers: h, body: body === undefined ? undefined : JSON.stringify(body) })
  const text = await res.text()
  let json = null
  try { json = JSON.parse(text) } catch { /* 非 JSON */ }
  return { status: res.status, json, text }
}

const TS = Date.now().toString().slice(-8)

// ---- 公钥与验签（stub 侧以 MoAI 公钥验 mesh token：能验不能造）----
const si = await api('GET', '/api/common/serverinfo')
const publicKey = crypto.createPublicKey({ key: Buffer.from(si.json.rsaPublic, 'base64'), format: 'der', type: 'spki' })
const rsa = (plain) => crypto.publicEncrypt({ key: publicKey, padding: crypto.constants.RSA_PKCS1_PADDING }, Buffer.from(plain, 'utf8')).toString('base64')

function verifyMeshToken(token) {
  const parts = token.split('.')
  if (parts.length !== 3) return false
  const header = JSON.parse(Buffer.from(parts[0], 'base64url').toString('utf8'))
  if (header.typ !== 'access_token' || header.alg !== 'RS256') return false
  const ok = crypto.verify('sha256', Buffer.from(`${parts[0]}.${parts[1]}`), publicKey, Buffer.from(parts[2], 'base64url'))
  if (!ok) return false
  try {
    const payload = JSON.parse(Buffer.from(parts[1], 'base64url').toString('utf8'))
    return typeof payload.exp === 'number' && payload.exp * 1000 > Date.now()
  } catch {
    return false
  }
}

// ---- stub 子系统：/api/open/capabilities（验签）+ /api/open/mcp（最小 JSON-RPC，供后续联调）----
const stub = http.createServer((req, res) => {
  const url = (req.url ?? '').split('?')[0]
  if (url !== '/api/open/capabilities' && url !== '/api/open/mcp') {
    res.writeHead(404).end()
    return
  }

  const auth = req.headers.authorization ?? ''
  const token = auth.startsWith('Bearer ') ? auth.slice(7) : ''
  if (!verifyMeshToken(token)) {
    res.writeHead(401, { 'Content-Type': 'application/json; charset=utf-8' })
    res.end(JSON.stringify({ error: { message: 'mesh token 验签失败.', type: 'authentication_error', code: 'invalid_token' } }))
    return
  }

  if (url === '/api/open/capabilities') {
    res.writeHead(200, { 'Content-Type': 'application/json; charset=utf-8' })
    res.end(JSON.stringify({
      subsystem: { name: 'Stub 报表', description: 'e2e 探针用 stub 子系统' },
      capabilities: [
        {
          id: 'report',
          name: '报表生成',
          description: '按参数生成报表（e2e stub 工具）。',
          tools: [{ name: 'gen_report', title: '生成报表', description: '生成一份 e2e 探针报表。', inputSchema: JSON.stringify({ type: 'object', properties: { title: { type: 'string' } } }) }],
        },
      ],
    }))
    return
  }

  // /api/open/mcp：最小 JSON-RPC（initialize/tools list/call echo），联调用
  let body = ''
  req.on('data', (chunk) => { body += chunk })
  req.on('end', () => {
    let rpc = null
    try { rpc = JSON.parse(body) } catch { }
    const id = rpc?.id ?? null
    const method = rpc?.method ?? ''
    let result = null
    if (method === 'initialize') {
      result = { protocolVersion: rpc?.params?.protocolVersion ?? '2025-06-18', capabilities: { tools: {} }, serverInfo: { name: 'stub-report', version: '1.0.0' } }
    } else if (method === 'tools/list') {
      result = { tools: [{ name: 'gen_report', title: '生成报表', description: '生成一份 e2e 探针报表。', inputSchema: { type: 'object', properties: { title: { type: 'string' } } } }] }
    } else if (method === 'tools/call') {
      result = { content: [{ type: 'text', text: JSON.stringify({ ok: true, echo: rpc?.params?.arguments ?? {} }) }] }
    } else {
      res.writeHead(400, { 'Content-Type': 'application/json' })
      res.end(JSON.stringify({ error: 'unsupported method' }))
      return
    }
    res.writeHead(200, { 'Content-Type': 'application/json' })
    res.end(JSON.stringify({ jsonrpc: '2.0', id, result }))
  })
})

await new Promise((resolve) => stub.listen(0, '127.0.0.1', resolve))
const stubPort = stub.address().port
const stubOrigin = `http://127.0.0.1:${stubPort}`

try {
  // ---- root 登录 ----
  const login = await api('POST', '/api/auth/login', { body: { userName: 'admin', password: rsa('abcd123456') } })
  check('SC-01 root 登录', login.status === 200 && !!login.json?.accessToken, `${login.status} ${login.text.slice(0, 120)}`)
  if (!login.json?.accessToken) process.exit(1)
  const root = login.json.accessToken

  // ---- 造两个团队与各自 owner（成员即 owner，免拉人）----
  const mkuser = async (p) => {
    const name = `${p}${TS}`
    const reg = await api('POST', '/api/auth/register', { body: { userName: name, email: `${name}@test.local`, nickName: name, phone: `15${Date.now().toString().slice(-8)}${Math.floor(Math.random() * 90 + 10)}`.slice(0, 11), password: rsa('Test1234') } })
    const l = await api('POST', '/api/auth/login', { body: { userName: name, password: rsa('Test1234') } })
    return { userId: l.json?.userId, token: l.json?.accessToken }
  }
  const ownerA = await mkuser('owna')
  const ownerB = await mkuser('ownb')
  const teamA = await api('POST', '/api/team', { token: ownerA.token, body: { name: `cap-team-a-${TS}`, description: 'e2e' } })
  const teamB = await api('POST', '/api/team', { token: ownerB.token, body: { name: `cap-team-b-${TS}`, description: 'e2e' } })
  const teamAId = Number(teamA.json?.value ?? 0)
  const teamBId = Number(teamB.json?.value ?? 0)
  check('SC-02 创建团队 A/B', teamAId > 0 && teamBId > 0, `${teamA.status} ${teamB.status}`)

  // ---- 登记子系统：基地址=stub，指定团队授权 A，scope=capability:invoke ----
  const key = `capstub${TS}`
  const created = await api('POST', '/api/subsystem/create', {
    token: root,
    body: { appType: 'subsystem', key, name: 'Stub 报表', description: 'e2e', baseUrl: stubOrigin, teamScope: 'specifiedTeams', teamIds: [teamAId], scopes: ['capability:invoke'] },
  })
  check('SC-03 登记 stub 子系统（基地址+指定团队+scope）', created.status === 200, `${created.status} ${created.text.slice(0, 160)}`)
  if (created.status !== 200) process.exit(1)
  const subsystemId = created.json.id

  // ---- 团队 A 成员查询能力（MoAI 自签 token 出站 → stub 公钥验签 → 探测缓存 → 团队可见）----
  const listA = await api('GET', `/api/team/${teamAId}/subsystem/capabilities`, { token: ownerA.token })
  const itemA = (listA.json?.items ?? []).find((x) => x.subsystemId === subsystemId)
  check('SC-04 团队 A 能力概览（自签 token 过 stub 验签）', listA.status === 200 && itemA?.online === true && itemA?.toolCount === 1, `${listA.status} ${listA.text.slice(0, 160)}`)

  const detailA = await api('GET', `/api/team/${teamAId}/subsystem/${subsystemId}/capabilities`, { token: ownerA.token })
  check('SC-05 团队 A 能力清单代理（gen_report 工具）',
    detailA.status === 200 && detailA.json?.online === true && detailA.json?.catalog?.capabilities?.[0]?.tools?.[0]?.name === 'gen_report', `${detailA.status} ${detailA.text.slice(0, 160)}`)

  // ---- 团队 B 成员：未授权团队不可见 ----
  const listB = await api('GET', `/api/team/${teamBId}/subsystem/capabilities`, { token: ownerB.token })
  const leaked = (listB.json?.items ?? []).some((x) => x.subsystemId === subsystemId)
  check('SC-06 未授权团队 B 不可见该子系统能力', listB.status === 200 && !leaked, `${listB.status} ${listB.text.slice(0, 160)}`)

  const detailB = await api('GET', `/api/team/${teamBId}/subsystem/${subsystemId}/capabilities`, { token: ownerB.token })
  check('SC-07 团队 B 查详情 404', detailB.status === 404, `${detailB.status} ${detailB.text.slice(0, 120)}`)
} finally {
  // ---- 清理 ----
  try {
    const login = await api('POST', '/api/auth/login', { body: { userName: 'admin', password: rsa('abcd123456') } })
    const list = await api('GET', '/api/subsystem/list', { token: login.json.accessToken })
    const mine = (list.json?.items ?? []).find((x) => x.key?.startsWith('capstub'))
    if (mine?.id) await api('DELETE', `/api/subsystem/${mine.id}`, { token: login.json.accessToken })
  } catch { /* 清理尽力而为 */ }
  stub.close()
}

console.log(`\n结果: PASS=${PASS} FAIL=${FAIL}`)
process.exit(FAIL > 0 ? 1 : 0)
