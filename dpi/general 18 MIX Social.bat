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

start "zapret: %~n0" /min "%BIN%winws2.exe" --wf-tcp-out=443 --wf-udp-out=443 ^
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
--name="X TLS" ^
--filter-tcp=443 ^
--hostlist-domains=x.com,twitter.com,twimg.com,t.co ^
--import=h ^
--payload=tls_client_hello ^
--lua-desync=multisplit:pos=1,midsld ^
--new ^
--name="Meta TLS" ^
--filter-tcp=443 ^
--hostlist-domains=instagram.com,cdninstagram.com,facebook.com,fbcdn.net,fb.com,messenger.com ^
--import=h ^
--payload=tls_client_hello ^
--lua-desync=multisplit:pos=1,midsld ^
--new ^
--name="Reddit TLS" ^
--filter-tcp=443 ^
--hostlist-domains=reddit.com,redd.it,redditstatic.com,redditmedia.com ^
--import=h ^
--payload=tls_client_hello ^
--lua-desync=multisplit:pos=1,midsld ^
--new ^
--name="Selected QUIC" ^
--filter-udp=443 ^
--hostlist-domains=x.com,twitter.com,twimg.com,t.co,instagram.com,cdninstagram.com,facebook.com,fbcdn.net,fb.com,messenger.com,reddit.com,redd.it,redditstatic.com,redditmedia.com ^
--import=h ^
--payload=quic_initial ^
--lua-desync=fake:blob=quic_google2:repeats=3
