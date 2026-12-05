# 2.20.1 Plex correction

Films belong to the host, with a separate Films tab beside the YouTube Screen tab. Operator camera controls remain separate. The server rejects operator movie control.

Root cause of missing library: production screen_fetcher.py was the pre-Plex version, and screen.json lacked plex_env. The deployed world/client supported films, but the auxiliary fetcher was omitted from 2.20 deployment. Existing server-only Plex credentials successfully list 586 movie titles and the selected NAS movie is readable.

Deployment must back up and copy both screen_fetcher.py and plex_library.py, merge plex_env into the existing configuration, and verify live status.json contains films, in addition to normal world/adapter deployment.
