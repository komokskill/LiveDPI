@echo off
rem The standalone BAT files use the same fixed defaults as LiveDPI.
if /i "%~1"=="load_game_filter" (
    set "GameFilterTCP=12"
    set "GameFilterUDP=12"
)
if /i "%~1"=="load_youtube_ws" (
    set "YoutubeWSOptions=--wf-tcp-empty=1 --ipcache-hostname=1 --lua-init=@"..\lua\wssize-compensate.lua" --lua-init=@"..\lua\wssize-retry.lua""
    set "YoutubeWSProfile=--name=GooglevideoWS --filter-tcp=443 --hostlist-domains=googlevideo.com --payload=all --in-range=-s1 --lua-desync=wssize_first_retry --lua-desync=wssize_compensate --in-range=x --lua-desync=wssize:wsize=1:scale=1 --payload=tls_client_hello --lua-desync=multidisorder:pos=1,midsld-1:ip_id=zero --new"
)
exit /b 0
