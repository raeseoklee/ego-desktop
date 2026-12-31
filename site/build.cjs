const {mkdirSync,readFileSync,writeFileSync,copyFileSync,existsSync}=require('node:fs')
const assert=require('node:assert/strict')
const site='https://raeseoklee.github.io/ego-desktop/',repo='https://github.com/raeseoklee/ego-desktop'
const out='artifacts/pages/',paths=['','setup/','examples/','compare/']
const stable='0.4.0',beta='0.9.0-beta.2'
const rel=v=>repo+'/releases/tag/v'+v
const pages=[]
function write(file,data){mkdirSync(out+file.slice(0,file.lastIndexOf('/')+1),{recursive:true});writeFileSync(out+file,data)}
write('style.css',readFileSync('site/style.css'))
copyFileSync('assets/EgoDesktop.ico',out+'icon.ico')
for(const lang of ['en','ko']){
 const k=lang==='ko', t=(en,ko)=>k?ko:en, loc=t('','.ko')
 const url=(n,l=lang)=>site+(l==='ko'?'ko/':'')+paths[n]
 const doc=p=>repo+'/blob/main/'+p+loc+'.md'
 const img=p=>site+p+loc+'.png'
 for(const p of ['dashboard','comparison','library','manual'])copyFileSync('docs/media/'+p+loc+'.png',out+p+loc+'.png')
 const labels=t(['Home','Setup','Examples','Compare'],['홈','설치 안내','사용 예시','비교'])
 const titles=t(['Ego Desktop — Windows desktop automation with MCP','Connect an MCP client to Ego Desktop on Windows','Windows app testing and support examples with Ego Desktop','Ego Desktop, Anode and Playwright for Windows automation'],
 ['Ego Desktop — MCP로 별도 Windows 화면에서 앱 자동화하기','Windows에서 Ego Desktop 설치 및 MCP 클라이언트 연결','Ego Desktop으로 Windows 앱 테스트와 고객 문의 재현하기','Windows 자동화 도구 비교 — Ego Desktop, Anode, Playwright'])
 const descriptions=t([
 'Ego Desktop is a local MCP server for Windows x64. An AI agent uses apps in a separate Windows child session while you keep your mouse and keyboard.',
 'Install the Windows app, approve a test application and connect Codex, Claude Code or another stdio MCP client. Verify the session without sending input.',
 'Try sample prompts for desktop UI tests, layout checks and support cases. Review the first failed step in a saved scenario.',
 'Choose a Windows desktop or browser automation tool. Compare Child Session, Windows Sandbox and Hyper-V for testing Windows applications.'
 ],[
 'Ego Desktop은 Windows x64용 로컬 MCP 서버입니다. AI 에이전트가 별도 자식 세션에서 앱을 조작하는 동안 내 화면에서 마우스와 키보드를 계속 쓸 수 있습니다.',
 'Windows에 앱을 설치하고 테스트 앱을 허용한 뒤 Codex, Claude Code 등 표준 입출력을 지원하는 MCP 클라이언트를 연결하세요. 입력 없이 연결을 확인할 수 있습니다.',
 '예시 요청으로 화면 배치와 버튼 상태를 확인하고 고객 문의를 재현하세요. 저장한 시나리오에서 처음 실패한 단계를 찾는 방법도 알아보세요.',
 '작업에 맞는 Windows 데스크톱 또는 브라우저 자동화 도구를 선택하세요. 자식 세션, Windows Sandbox, Hyper-V의 차이를 정리했습니다.'
 ])
 const faq=t([
 ['Can I keep typing while an agent works?','Yes. The agent sends input to a separate Windows child session. You keep using the parent desktop. Windows may ask you to sign in when you connect.'],
 ['Does a child session isolate my files?','No. Both desktops use the same Windows account. They share access to files, settings and credentials. Use trusted software and sample data.'],
 ['Do I need to write UI Automation code?','No. Ask your MCP client to inspect the controls. If the app exposes a button name or AutomationId, the agent can use it. Custom controls may require a screenshot and coordinates.'],
 ['How do I stop the agent?','Select Take over in the preview. Automation stops at the next checkpoint. Only you can return control. Completed actions are not undone.'],
 ['Where do screenshots go?','The local preview is unmasked. If you allow capture, your MCP client can send images to an external model. Review its data policy first.']
 ],[
 ['에이전트가 작업할 때도 타이핑할 수 있나요?','네. 에이전트는 Windows 자식 세션에서 입력하고, 사용자는 원래 화면에서 계속 작업할 수 있습니다. 연결할 때 Windows가 로그인을 요청할 수 있습니다.'],
 ['자식 세션을 쓰면 내 파일도 분리되나요?','두 화면은 같은 Windows 계정으로 파일, 설정과 자격 증명에 접근합니다. 신뢰하는 앱과 예시 데이터만 사용하세요.'],
 ['UI 자동화 코드를 직접 작성해야 하나요?','아니요. MCP 클라이언트에 화면 요소를 확인해 달라고 요청하세요. 앱이 버튼 이름이나 AutomationId를 제공하면 에이전트가 이를 사용합니다. 직접 그린 화면 요소는 캡처와 좌표가 필요할 수 있습니다.'],
 ['에이전트를 어떻게 멈추나요?','미리보기에서 직접 제어를 누르면 다음 중단 지점에서 자동화가 멈춥니다. 사용자만 제어권을 돌려줄 수 있습니다. 이미 실행한 작업은 그대로 남습니다.'],
 ['화면 캡처는 어디로 전송되나요?','로컬 미리보기에는 민감한 정보가 그대로 보입니다. 캡처를 허용하면 MCP 클라이언트가 외부 모델에 이미지를 보낼 수 있습니다. 먼저 서비스의 데이터 처리 방침을 확인하세요.']
 ])
 const figure=(p,alt)=>`<figure><div class="frame"><a href="${img(p)}"><img src="${img(p)}" alt="${alt}"></a></div><figcaption>${alt}</figcaption></figure>`
 const download=`<div class="row"><a class="primary" href="${rel(beta)}">${t('Get the beta','베타 다운로드')} · ${beta} ↓</a><a href="${rel(stable)}">${t('Stable','정식')} ${stable} ↗</a></div>
 <small>${t('Unsigned installers. Setup replaces your current version. Back up your settings.','미서명 설치 파일입니다. 기존 버전을 교체하므로 설정을 먼저 백업하세요.')} <a href="${doc('SECURITY')}">${t('Verify the build','빌드 출처 확인')}</a></small>`
 const home=`<div class="hero"><div><div class="tag">Windows x64 &nbsp; / &nbsp; MCP · stdio</div>
 <h1>${t('Keep your desktop.<span>Give AI its own.</span>','내 화면은 그대로.<span>AI는 다른 화면에서.</span>')}</h1>
 <p class="lead">${descriptions[0]}</p>${download}</div>
 ${figure('dashboard',t('Sample dashboard from v0.3.0. The blue edge marks agent activity.','0.3.0 대시보드 예시입니다. 에이전트가 작업할 때 테두리가 파란색으로 빛납니다.'))}</div>
 <section><h2>${t('Start with a test app','테스트 앱으로 시작하기')}</h2>
 <div class="grid">${[1,2,3].map(i=>`<a href="${url(i)}"><b>0${i} / ${labels[i]}</b><h3>${titles[i]} ↗</h3><p>${descriptions[i]}</p></a>`).join('')}</div></section>
 <section><h2>${t('Before you connect','연결하기 전에')}</h2>
 <p>${t('Child sessions share your Windows account. The stable installer defaults to Full access. New beta profiles use Restricted access with capture and recording off. After upgrading, review and save your permissions in Access &amp; privacy before connecting.','자식 세션은 현재 Windows 계정을 공유합니다. 정식 버전의 기본값은 전체 허용입니다. 베타에서 새로 설정하면 제한 모드로 시작하고 캡처와 녹화가 꺼져 있습니다. 업그레이드했다면 연결 전에 권한 및 개인정보에서 기존 권한을 확인하고 다시 저장하세요.')}</p>
 ${faq.map(([q,a])=>`<details><summary>${q}</summary><p>${a}</p></details>`).join('')}</section>`
 const steps=t([
 'Download the Windows x64 installer. Check the SHA-256 and the GitHub build attestation. Install the app for your account. It includes the MCP server and .NET runtime.',
 'Open Access &amp; privacy. Choose Restricted, add a trusted test app and save your changes. Leave screenshots and recording off. A child session shares your files and credentials.',
 'Select Child Session. Enable child sessions if prompted. This machine setting needs administrator approval. Start the session. Sign in only through Windows.',
 'Select Test connection. Under MCP server · stdio, copy the command path. In your MCP client, add ego-desktop as a local stdio server. Use that path without arguments. Restart the client.'
 ],[
 'Windows x64 설치 파일을 내려받아 SHA-256과 GitHub 빌드 출처를 확인하세요. 현재 계정에 설치하면 MCP 서버와 .NET 런타임도 함께 설치됩니다.',
 '권한 및 개인정보에서 제한 모드를 선택하고 신뢰하는 테스트 앱을 추가한 뒤 저장하세요. 캡처와 녹화는 꺼 두세요. 자식 세션은 원래 화면과 파일 및 자격 증명을 공유합니다.',
 'Child Session을 선택하세요. 자식 세션을 활성화하려면 관리자 승인이 필요합니다. 세션을 시작하고 Windows 로그인 창에서만 인증하세요.',
 '연결 테스트를 누르세요. MCP 서버 · stdio에서 실행 파일 경로를 복사하세요. 클라이언트에 ego-desktop을 로컬 stdio 서버로 추가하고 인수 없이 복사한 경로를 지정하세요. 클라이언트를 다시 시작하세요.'
 ])
 const setup=`${download}<h2>${t('Install and connect','설치와 연결')}</h2><ol>${steps.map(v=>`<li>${v}</li>`).join('')}</ol>
 <p>${t('For clients that use mcpServers, replace YourName with your account folder. Use Copy TOML for Codex.','mcpServers 형식을 쓰는 클라이언트에서는 아래 YourName을 실제 계정 폴더명으로 바꾸세요. Codex에서는 TOML 복사를 사용하세요.')}</p>
 <pre><code>${JSON.stringify({mcpServers:{'ego-desktop':{command:'C:\\Users\\YourName\\AppData\\Local\\Programs\\Ego Desktop\\EgoDesktop.Mcp.exe'}}},null,2)}</code></pre>
 <h2>${t('First request','첫 요청')}</h2>
 <blockquote>${t('Use ego-desktop to call session_status and session_check. Report the control owner and resolution. Do not send input.','ego-desktop에서 session_status와 session_check를 호출해 제어권과 해상도를 알려줘. 마우스나 키보드 입력은 보내지 마.')}</blockquote>
 <p>${t('If the session is offline, check the dashboard. Stop if the user has control. Codex CLI and Claude Code passed local tool discovery and status checks.','연결이 끊겼다면 대시보드를 확인하세요. 사용자가 직접 제어 중이면 작업을 멈추세요. Codex CLI와 Claude Code에서 로컬 도구 검색과 상태 조회를 확인했습니다.')}</p>
 ${figure('comparison',t('Beta dashboard before a connection','연결 전 베타 대시보드'))}
 <a href="${doc('GUIDE')}">${t('Client configuration and troubleshooting','클라이언트 설정과 문제 해결')} ↗</a>`
 const examples=t([
 ['Check a desktop app','Open the approved inventory app. Find sample order A-102. Check that Export is enabled. Leave the order unchanged.','Use snapshot and find to inspect UI Automation controls. Use assert_element to check the button state.'],
 ['Check layout at two resolutions','At 1280 × 720 and 1920 × 1080, check whether the last button is visible. Capture only the test window.','Allow window capture first. Use session_resize when the child desktop is idle. Check the actual size with session_check.'],
 ['Reproduce a support issue','Run the saved quantity test on each approved environment. Report the first failed step. Do not submit the order.','In the beta, review inputs for each target. Enable comparison for this run only. scenario_matrix runs the steps in sequence. Compare the summaries with compare_runs.']
 ],[
 ['데스크톱 앱 확인','허용한 재고 앱에서 예시 주문 A-102를 찾아 내보내기 버튼이 활성화됐는지 확인해 줘. 주문 내용은 바꾸지 마.','snapshot과 find로 UI 자동화 요소를 찾고 assert_element로 버튼 상태를 확인합니다.'],
 ['두 해상도에서 화면 확인','1280 × 720과 1920 × 1080에서 마지막 버튼이 잘리지 않는지 확인해 줘. 테스트 창만 캡처해 줘.','먼저 창 캡처를 허용하세요. 자식 세션이 유휴 상태일 때 session_resize로 해상도를 바꾸고 session_check로 실제 크기를 확인합니다.'],
 ['고객 문의 재현','승인한 환경에서 저장된 수량 변경 테스트를 실행하고 처음 실패한 단계를 알려줘. 주문은 전송하지 마.','베타에서 환경별 입력값을 검토하고 이번 실행에만 비교를 허용하세요. scenario_matrix로 차례로 실행한 뒤 compare_runs로 결과를 비교합니다.']
 ])
 const cases=examples.map(([q,a,n])=>`<h2>${q}</h2><blockquote>${a}</blockquote><p>${n}</p>`).join('')+figure('library',t('Beta scenario editor','베타 시나리오 편집기'))+`<a href="${doc('docs/automation')}">${t('MCP tool reference','MCP 도구 사용법')} ↗</a>`
 const choices=[
 ['Ego Desktop',url(1),t('Choose the Windows dashboard for a live preview, manual takeover and saved test scenarios. The beta adds a scenario editor.','실시간 미리보기를 보며 직접 제어하거나 저장한 테스트를 다시 실행할 때 적합합니다. 베타에서는 시나리오를 편집할 수 있습니다.')],
 ['Anode','https://github.com/skulitom/Anode',t('Consider Anode if you need a CLI as well as MCP for a separate Windows session. Check the project documentation for installation and permissions.','별도 Windows 세션을 MCP와 명령줄에서 모두 사용하려면 Anode를 살펴보세요. 설치 방법과 권한은 프로젝트 안내를 확인하세요.')],
 ['Playwright','https://playwright.dev/docs/intro',t('For browser-only tests, Playwright Test supports Chromium, Firefox and WebKit. Choose a desktop tool if you must also inspect native Windows controls.','브라우저 테스트에는 Chromium, Firefox, WebKit을 지원하는 Playwright Test를 고려하세요. Windows 앱의 기본 컨트롤까지 확인해야 한다면 데스크톱 도구를 선택하세요.')]]
 const compare=`<h2>${t('Which tool fits the task?','작업에 맞는 도구는 무엇인가요?')}</h2><dl>${choices.map(([name,u,n])=>`<dt><a href="${u}">${name} ↗</a></dt><dd>${n}</dd>`).join('')}</dl>
 <h2>${t('Which Windows environment should I use?','어떤 Windows 환경을 써야 하나요?')}</h2>
 <dl><dt>Child Session</dt><dd>${t('Use one separate desktop for routine checks. Both desktops use the same Windows account and share file access.','일상적인 확인 작업에 별도 화면 한 개를 사용합니다. 두 화면은 같은 Windows 계정으로 파일에 접근합니다.')}</dd>
 <dt>Windows Sandbox</dt><dd>${t('Use a disposable environment for a fresh profile. Copy out required results before closing it.','새 프로필에서 테스트할 때 사용합니다. 환경을 닫기 전에 필요한 결과를 꺼내 두세요.')}</dd>
 <dt>Hyper-V</dt><dd>${t('Use a dedicated Windows VM to reproduce issues on a specific OS build. You supply the VM and guest credentials.','특정 Windows 빌드에서 문제를 재현할 때 사용합니다. 테스트용 가상 머신과 게스트 계정을 따로 준비하세요.')}</dd></dl>
 <aside>${t('Sandbox and Hyper-V are experimental. Local worker tests do not establish end-to-end guest compatibility.','Sandbox와 Hyper-V는 실험 단계입니다. 로컬 워커를 시험했으며 실제 게스트 연결부터 실행까지의 검증은 남아 있습니다.')} <a href="${doc('docs/readiness')}">${t('Test status','검증 현황')} ↗</a></aside>
 ${figure('manual',t('Example of manual control in the child session','자식 세션에서 사용자가 직접 제어하는 예시'))}
 <a href="${doc('docs/environments')}">${t('Environment guide','환경별 사용법')} ↗</a>`
 for(const [i,body] of [home,setup,cases,compare].entries()){
  const href=url(i),title=titles[i],description=descriptions[i],image=img(['dashboard','comparison','library','manual'][i])
  const schema={'@context':'https://schema.org','@graph':[
   {'@type':'WebPage',url:href,name:title,description,inLanguage:lang,image,about:{'@id':url(0)+'#app'}},
   {'@type':'SoftwareApplication','@id':url(0)+'#app',name:'Ego Desktop',url:url(0),description:descriptions[0],operatingSystem:'Windows x64',applicationCategory:'DeveloperApplication',sameAs:[repo,'https://registry.modelcontextprotocol.io/v0.1/servers/io.github.raeseoklee%2Fego-desktop/versions/latest'],license:repo+'/blob/main/LICENSE',downloadUrl:rel(stable),softwareVersion:stable,installUrl:url(1),screenshot:img('dashboard'),offers:{'@type':'Offer',price:'0',priceCurrency:'USD'}},
   ...i?[]:[{'@type':'FAQPage',mainEntity:faq.map(([name,text])=>({'@type':'Question',name,acceptedAnswer:{'@type':'Answer',text}}))}]]}
  const html=`<!doctype html>
<html lang="${lang}"><head>
<meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>${title}</title><meta name="description" content="${description}">
<link rel="canonical" href="${href}">
${['en','ko','x-default'].map(l=>`<link rel="alternate" hreflang="${l}" href="${url(i,l)}">`).join('\n')}
<link rel="icon" href="${site}icon.ico"><link rel="stylesheet" href="${site}style.css">
<meta property="og:type" content="website"><meta property="og:site_name" content="Ego Desktop">
<meta property="og:title" content="${title}"><meta property="og:description" content="${description}">
<meta property="og:image" content="${image}"><meta property="og:url" content="${href}">
<meta name="twitter:card" content="summary_large_image">
<script type="application/ld+json">${JSON.stringify(schema)}</script></head>
<body><header><a class="brand" href="${url(0)}"><img width="30" height="30" alt="" src="${site}icon.ico">Ego Desktop</a>
<nav>${labels.map((l,j)=>`<a href="${url(j)}"${i===j?' aria-current="page"':''}>${l}</a>`).join('')}<a href="${repo}">GitHub ↗</a></nav>
<a class="lang" lang="${t('ko','en')}" href="${url(i,t('ko','en'))}">${t('한국어','English')}</a></header>
<main>${i?`<article><div class="tag">Ego Desktop / 0${i}</div><h1>${title}</h1><p class="lead">${description}</p>${body}</article>`:body}</main>
<footer><strong>Ego Desktop · MIT</strong><a href="${doc('SECURITY')}">${t('Security','보안')}</a><a href="${doc('PRIVACY')}">${t('Privacy','개인정보')}</a><a href="${doc('README')}">${t('Documentation','문서')}</a><a href="https://registry.modelcontextprotocol.io/v0.1/servers/io.github.raeseoklee%2Fego-desktop/versions/latest">MCP Registry</a><a href="${site}llms.txt">llms.txt</a><a href="${site}sitemap.xml">Sitemap</a></footer></body></html>`
  pages.push({href,html})
  write(href.slice(site.length)+'index.html',html)
 }
}
write('sitemap.xml',`<?xml version="1.0" encoding="UTF-8"?>
<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">
${pages.map(p=>`<url><loc>${p.href}</loc></url>`).join('\n')}
</urlset>`)
write('llms.txt',readFileSync('llms.txt'))
for(const {href,html} of pages){
 assert(html.includes(`rel="canonical" href="${href}"`))
 assert.equal(html.match(/<h1>/g).length,1)
 JSON.parse(html.match(/application\/ld\+json">(.+?)<\/script>/)[1])
 for(const [,u] of html.matchAll(/(?:href|src)="([^"]+)"/g)){
  assert(u.startsWith('https://'),u)
  if(u.startsWith(site))assert(existsSync(out+u.slice(site.length)+(u.endsWith('/')?'index.html':'')),u)
  if(u.startsWith(repo+'/blob/main/'))assert(existsSync(u.slice((repo+'/blob/main/').length)),u)
 }
}
assert.equal(new Set(pages.map(p=>p.href)).size,8)
console.log('Verified 8 pages, canonical URLs, linked files and structured data')
