# Проверяет, какие подложки действительно отдают тайлы, и печатает статус.
param(
    [int]$Zoom = 12,
    [int]$X = 2479,
    [int]$Y = 1283
)

$sources = [ordered]@{
    "OSM"            = "https://tile.openstreetmap.org/$Zoom/$X/$Y.png"
    "CartoLight"     = "https://a.basemaps.cartocdn.com/light_all/$Zoom/$X/$Y.png"
    "CartoDark"      = "https://a.basemaps.cartocdn.com/dark_all/$Zoom/$X/$Y.png"
    "OpenTopoMap"    = "https://tile.opentopomap.org/$Zoom/$X/$Y.png"
    "Yandex"         = "https://core-renderer-tiles.maps.yandex.net/tiles?l=map&x=$X&y=$Y&z=$Zoom&scale=1&lang=ru_RU"
    "2GIS"           = "https://tile0.maps.2gis.com/v2/tiles/online_hd/$Zoom/$X/$Y.png"
    "EsriImagery"    = "https://server.arcgisonline.com/ArcGIS/rest/services/World_Imagery/MapServer/tile/$Zoom/$Y/$X"
    "GoogleStreets"  = "https://mt1.google.com/vt/lyrs=m&x=$X&y=$Y&z=$Zoom"
    "GoogleSatellite" = "https://mt1.google.com/vt/lyrs=s&x=$X&y=$Y&z=$Zoom"
    "GoogleHybrid"   = "https://mt1.google.com/vt/lyrs=y&x=$X&y=$Y&z=$Zoom"
    "GoogleTerrain"  = "https://mt1.google.com/vt/lyrs=p&x=$X&y=$Y&z=$Zoom"
    "WikimediaMaps"  = "https://maps.wikimedia.org/osm-intl/$Zoom/$X/$Y.png"
}

foreach ($pair in $sources.GetEnumerator()) {
    try {
        $response = Invoke-WebRequest -Uri $pair.Value -UseBasicParsing -TimeoutSec 12 -UserAgent "Mozilla/5.0 TileMap/2.0"
        $type = $response.Headers["Content-Type"]
        $length = $response.RawContentLength
        Write-Output ("{0,-16} {1} {2} {3} байт" -f $pair.Key, $response.StatusCode, $type, $length)
    }
    catch {
        $status = "нет ответа"
        if ($_.Exception.Response) {
            $status = [int]$_.Exception.Response.StatusCode
        }

        Write-Output ("{0,-16} ОШИБКА {1}" -f $pair.Key, $status)
    }
}
