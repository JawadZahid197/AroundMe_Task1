// Run with Node 22+ on Windows against the local demo only.
import assert from 'node:assert/strict';
import {execFileSync} from 'node:child_process';
import {join} from 'node:path';
import {readFileSync,readdirSync,unlinkSync} from 'node:fs';
const iis = process.argv.includes('--iis');
const base = iis ? 'http://localhost:8080' : 'http://127.0.0.1:5187';
const instance = iis ? '.\\SQLEXPRESS' : '(localdb)\\MSSQLLocalDB';
const prefix = 'Eval'+crypto.randomUUID().replaceAll('-','').slice(0,16);
const password = crypto.randomUUID()+'Aa!';
const sql = q => execFileSync('sqlcmd',['-I','-S',instance,'-C','-b','-d','AroundMeDB','-Q',q],{encoding:'utf8'});
function client(){
    const cookies = new Map();
    let token;
    return async (path,fields,status=fields?302:200)=>{
        let body;
        if(fields){
            body=new FormData();
            for(const [k,v] of Object.entries(fields))body.append(k,v);
            if(token)body.append('__RequestVerificationToken',token);
        }
        const r=await fetch(base+path,{redirect:'manual',method:body?'POST':'GET',body,
            headers:{cookie:[...cookies].map(([k,v])=>k+'='+v).join('; ')}});
        for(const item of r.headers.getSetCookie()){
            const pair=item.split(';')[0], i=pair.indexOf('=');
            cookies.set(pair.slice(0,i),pair.slice(i+1));
        }
        const html=await r.text();
        assert.equal(r.status,status,path+' got '+r.status+' '+(html.match(/<li>[^<]+/g)||[]).join());
        token=html.match(/name="__RequestVerificationToken"[^>]*value="([^"]+)"/)?.[1]??token;
        return r.status===302?r.headers.get('location'):html;
    }
}
const a=client(), b=client(), anon=client();
const email=n=>prefix+n+'@example.invalid';
const preview=process.env.AROUNDME_PREVIEW || (iis ? 'C:/AroundMePublished/App_Data/MailPreview' : 'AroundMe/App_Data/MailPreview');
async function requestCode(c,n){
    assert.match(await c('/Account/Register'),/Local demo/,'Use preview mode only for these tests');
    const response=await c('/Account/SendConfirmation',{Email:email(n)},200);
    assert.match(response,/Verify your email/);
    for(const name of readdirSync(preview).filter(x=>/^[0-9a-f]{32}\.txt$/.test(x))){
        const file=join(preview,name);
        const mail=readFileSync(file,'utf8');
        if(mail.startsWith('To: '+email(n)+'\n')){
            const code=mail.match(/code is ([0-9]{6})/)[1];
            unlinkSync(file);
            assert.ok(!response.includes(code));
            return code;
        }
    }
    throw Error('No test mail found');
}
async function register(c,n){
    const form={Username:prefix+n,FullName:prefix,Email:email(n),City:'Lahore',Password:password,ConfirmPassword:password};
    const code=await requestCode(c,n);
    assert.match(await c('/Account/Register',form,200),/Verify your email to continue/);
    const verify=Code=>c('/Account/VerifyEmail',{Email:email(n),Code},200);
    const wrong=code==='000000'?'000001':'000000';
    assert.match(await verify(wrong),/Invalid or expired/);
    const setup=await verify(code);
    const Ticket=setup.match(/name="Ticket"[^>]*value="([A-F0-9]{64})"/)?.[1];
    assert.ok(Ticket,'Verified signup ticket');
    assert.match(await verify(code),/Invalid or expired/);
    assert.match(await c('/Account/Register',{...form,Email:email(3),Ticket},200),/Verify your email to continue/);
    if(n===1){
        for(const weak of ['Short1!','alllowercase123!','ALLUPPERCASE123!','MissingDigit!','MissingSymbol123','WhitespaceOnly1 ']){
            const rejected=await c('/Account/Register',{...form,Ticket,Password:weak,ConfirmPassword:weak},200);
            assert.match(rejected,/field-validation-error/);
        }
    }
    await c('/Account/Register',{...form,Ticket});
    assert.match(await c('/'),/My places/);
    assert.match(sql("select City from AroundMeIdentityDB.dbo.AspNetUsers where Email='"+email(n)+"' and EmailConfirmed=1"),/Lahore/);
    console.log('PASS code required, wrong code, replay, email substitution, password checks and confirmed signup');
}
let hub;
try{
    const home=await anon('/');
    assert.doesNotMatch(home,/search-form/);
    await anon('/Places/Create',null,302);
    const login=await anon('/Account/Login');
    if(login.includes("Continue with Google")){
        const challenge=new URL(await anon('/Account/Google',{}));
        assert.equal(challenge.origin,'https://accounts.google.com');
        assert.equal(challenge.searchParams.get('redirect_uri'),base+'/signin-google');
        assert.ok(challenge.searchParams.get('state'));
        console.log('PASS Google challenge and redirect URI (no provider login)');
    } else {
        await anon('/Account/Google',{},404);
        console.log('PASS Google disabled without credentials');
    }
    await anon('/lib/signalr/signalr.min.js');
    const cat=home.match(/categoryId=(\d+)/i)[1];
    const testCode=await requestCode(anon,3);
    const guess=Code=>anon('/Account/VerifyEmail',{Email:email(3),Code},200);
    for(let i=0;i<5;i++) await guess(testCode==='000000'?'000001':'000000');
    assert.match(await guess(testCode),/Invalid or expired/);
    console.log('PASS code disabled after five incorrect attempts');
    await register(a,1);
    await register(b,2);
    assert.match(sql("select City from AroundMeIdentityDB.dbo.AspNetUsers where Email='"+email(1)+"'"),/Lahore/);
    console.log('PASS guest authorization, registration, custom fields');
    const negotiate=await fetch(base+'/notifications/negotiate?negotiateVersion=1',{method:'POST'});
    const url=base+'/notifications?id='+encodeURIComponent((await negotiate.json()).connectionToken);
    hub=url;
    const poll=async()=> (await fetch(url,{signal:AbortSignal.timeout(10000)})).text();
    await poll();
    const handshake=poll();
    await fetch(url,{method:'POST',body:'{"protocol":"json","version":1}'+String.fromCharCode(30)});
    assert.match(await handshake,/\{\}/);
    const form={PlaceName:prefix,CategoryId:cat,Location:'Evaluation',Description:'Temporary integration test'};
    await a('/Places/Create');
    await a('/Places/Create',{...form,CategoryId:999999},200);
    await a('/Places/Create',{...form,Photo:new File(['invalid'],'bad.jpg')},200);
    const event=poll().catch(()=> '');
    const photo=new File([readFileSync(new URL('../AroundMe/wwwroot/images/cafe.jpg',import.meta.url))],'cafe.jpg');
    const details=await a('/Places/Create',{...form,Photo:photo});
    assert.ok((await event).includes(prefix),'SignalR delivery');
    const id=details.split('/').at(-1);
    const secondHome=await b('/');
    assert.ok(secondHome.includes(details) && secondHome.includes(prefix+'1'));
    assert.ok((await anon('/')).includes(details));
    console.log('PASS another member and a guest see the new post on their homepages');
    const page=await a(details);
    assert.match(page,/Edit place/);
    const img=page.match(/src="(\/Uploads\/[^"]+)"/)[1];
    await anon(img);
    assert.match(await a('/'),/Recently viewed/);
    assert.ok((await anon('/Home/CategoryResults?categoryId='+cat)).includes(prefix));
    console.log('PASS validation, create, photo, details, session, AJAX, SignalR');
    const edit='/Places/Edit/'+id, del='/Places/Delete/'+id, toggle='/Places/Toggle/'+id, comment='/Places/Comment/'+id;
    assert.doesNotMatch(await b(details),/Edit place/);
    await b(edit,null,404);
    await b(edit,form,404);
    await b(del,{},404);
    await client()(del,{},302);
    await a(edit);
    await a(edit,{...form,PlaceName:prefix+'Changed'});
    assert.ok((await a(details)).includes(prefix+'Changed'));
    await a(edit,{...form,RemovePhoto:true});
    await anon(img,null,404);
    await b(toggle,{});
    await b(toggle,{bookmark:true});
    await b(toggle,{bookmark:true});
    assert.match(await b(details),/Save place/);
    await b(toggle,{bookmark:true});
    await b(toggle,{});
    assert.doesNotMatch(await b(details),/Unlike/);
    await b(toggle,{});
    assert.ok((await b('/Places/Mine')).includes(prefix+'1'));
    assert.match(await b(details),/Unlike/);
    await b(comment,{body:'First tip'});
    const commentId=(await b(details)).match(/name="commentId" value="(\d+)"/)[1];
    await a(comment,{commentId,remove:true},404);
    await b(comment,{commentId,body:'Edited tip'});
    assert.match(await a(details),/Edited tip/);
    await b(comment,{commentId,remove:true});
    assert.doesNotMatch(await a(details),/Edited tip/);
    await b(comment,{body:'Dependent comment'});
    console.log('PASS owner checks, edits, photo removal, like, bookmark and comment CRUD');
    await a('/Account/Logout',{});
    assert.doesNotMatch(await a('/'),/Recently viewed/);
    await a('/Account/Login');
    await a('/Account/Login',{Email:email(1),Password:password});
    await a(details);
    await a(del,{});
    await b(details,null,404);
    assert.ok(!(await b('/')).includes('href="'+details+'"'));
    console.log('PASS deleted post disappears from the second homepage');
    assert.ok(!(await b('/Places/Mine')).includes(prefix+'1'));
    console.log('PASS logout, session clearing, login, delete with dependent records');
}finally{
    if(hub) await fetch(hub,{method:'DELETE'}).catch(()=>{});
    const emails="('"+email(1)+"','"+email(2)+"')";
    sql(`SET XACT_ABORT ON; BEGIN TRAN;
    SELECT UserId INTO #test FROM Users WHERE Email IN ${emails} AND FullName='${prefix}';
    DELETE FROM Comments WHERE UserId IN (SELECT UserId FROM #test);
    DELETE FROM Bookmarks WHERE UserId IN (SELECT UserId FROM #test);
    DELETE FROM Likes WHERE UserId IN (SELECT UserId FROM #test);
    DELETE FROM Places WHERE UserId IN (SELECT UserId FROM #test);
    DELETE FROM Users WHERE UserId IN (SELECT UserId FROM #test);
    DELETE FROM AroundMeIdentityDB.dbo.AspNetUsers WHERE Email IN ${emails} AND FullName='${prefix}';
    COMMIT;`);
    console.log('Cleaned up '+prefix);
}
