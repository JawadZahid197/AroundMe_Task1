$ErrorActionPreference = 'Stop'
$dir = Join-Path $PSScriptRoot 'AroundMe/wwwroot/images'
New-Item -ItemType Directory -Force $dir | Out-Null
$photos = @{
  'hero' = 'https://images.unsplash.com/photo-1501339847302-ac426a4a7cbb?w=1200&q=85'
  'cafe' = 'https://images.unsplash.com/photo-1442512595331-e89e73853f31?w=1200&q=85'
  'restaurant' = 'https://images.unsplash.com/photo-1517248135467-4c7edcad34c4?w=1200&q=85'
  'park' = 'https://images.unsplash.com/photo-1500530855697-b586d89ba3ee?w=1200&q=85'
  'study' = 'https://images.unsplash.com/photo-1497366754035-f200968a6e72?w=1200&q=85'
  'shopping' = 'https://images.unsplash.com/photo-1441986300917-64674bd600d8?w=1200&q=85'
  'auth' = 'https://images.unsplash.com/photo-1554118811-1e0d58224f24?w=1200&q=85'
}
foreach ($key in $photos.Keys) {
 try { Invoke-WebRequest -Uri $photos[$key] -OutFile (Join-Path $dir ($key + '.jpg')) -UseBasicParsing; Write-Host "Saved $key" } catch { Write-Warning "Could not download $key : $_" }
}
