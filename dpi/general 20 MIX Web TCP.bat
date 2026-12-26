@echo off
chcp 65001 > nul
:: 65001 - UTF-8

cd /d "%~dp0"
call service.bat status_zapret
call service.bat load_user_lists
echo:

set "BIN=%~dp0bin\"
set "LISTS=%~dp0lists\"
set "LUA=%~dp0lua\"
cd /d "%BIN%"

start "zapret: %~n0" /min "%BIN%winws2.exe" --wf-tcp-out=443 ^
--blob=zero4:0x00000000 ^
--lua-init=@"%LUA%blobs.lua" ^
--lua-init=@"%LUA%zapret-lib.lua" ^
--lua-init=@"%LUA%zapret-antidpi.lua" ^
--template=i ^
--ipset-exclude="%LISTS%ipset-exclude.txt" --ipset-exclude="%LISTS%ipset-exclude-user.txt" ^
--new ^
--template=h ^
--hostlist-exclude="%LISTS%list-exclude.txt" --hostlist-exclude="%LISTS%list-exclude-user.txt" ^
--import=i ^
--new ^
--name="YouTube TLS" ^
--filter-tcp=443 ^
--hostlist-domains=youtube.com,youtu.be,youtube-nocookie.com,googlevideo.com,ytimg.com,youtubei.googleapis.com,youtube.googleapis.com,yt3.ggpht.com,yt4.ggpht.com,yt3.googleusercontent.com,youtubeembeddedplayer.googleapis.com,youtubekids.com ^
--import=h ^
--payload=tls_client_hello ^
--lua-desync=multisplit:pos=1,midsld ^
--new ^
--name="Cloudflare TLS" ^
--filter-tcp=443 ^
--hostlist-domains=cloudflare.com,cloudflare-ech.com,cloudflareinsights.com,cloudflarestream.com,cloudflarestorage.com ^
--import=h ^
--payload=tls_client_hello ^
--lua-desync=multidisorder:pos=1,midsld ^
--new ^
--name="X TLS" ^
--filter-tcp=443 ^
--hostlist-domains=x.com,twitter.com,twimg.com,t.co ^
--import=h ^
--payload=tls_client_hello ^
--lua-desync=multisplit:pos=1,midsld-1,endhost-1:seqovl=717:seqovl_pattern=tls_google2 ^
--new ^
--name="Meta TLS" ^
--filter-tcp=443 ^
--hostlist-domains=instagram.com,cdninstagram.com,facebook.com,fbcdn.net,fb.com,messenger.com ^
--import=h ^
--payload=tls_client_hello ^
--lua-desync=multisplit:pos=1,midsld-1,endhost-1:seqovl=717:seqovl_pattern=tls_google2 ^
--new ^
--name="Reddit TLS" ^
--filter-tcp=443 ^
--hostlist-domains=reddit.com,redd.it,redditstatic.com,redditmedia.com ^
--import=h ^
--payload=tls_client_hello ^
--lua-desync=multisplit:pos=1,midsld-1,endhost-1:seqovl=717:seqovl_pattern=tls_google2
