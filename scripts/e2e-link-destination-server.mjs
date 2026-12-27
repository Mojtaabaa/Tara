import http from 'node:http'

const port = Number(process.env.E2E_DEST_PORT || 5099)

const server = http.createServer((req, res) => {
  if (req.url === '/health') {
    res.writeHead(200, { 'content-type': 'text/plain' })
    res.end('ok')
    return
  }

  res.writeHead(200, { 'content-type': 'text/html; charset=utf-8' })
  res.end(`<!doctype html><html><head><title>E2E Destination</title></head><body><h1>TARA_LINK_DESTINATION_OK</h1><p id="path">${req.url}</p></body></html>`)
})

server.listen(port, '127.0.0.1', () => {
  console.log(`e2e destination server listening on ${port}`)
})
