import sys
from proxy.tg_ws_proxy import main

if __name__ == "__main__":
    sys.argv += ["--host", "127.0.0.1", "--secret", sys.stdin.readline().strip()]
    main()

