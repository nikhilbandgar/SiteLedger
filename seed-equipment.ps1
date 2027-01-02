param(
    [Parameter(Mandatory = $true)]
    [string]$Token,
    [string]$ApiBase = "http://localhost:5000"
)

$ErrorActionPreference = "Stop"
$headers = @{
    Authorization  = "Bearer $Token"
    "Content-Type" = "application/json"
}

# 1. Fetch existing sites from your company
$sites = Invoke-RestMethod -Uri "$ApiBase/api/sites" -Headers $headers -Method Get
if (-not $sites -or $sites.Count -eq 0) {
    throw "No sites found in SiteLedger. Create at least one site first."
}
$site1 = $sites[0].id
$site2 = if ($sites.Count -gt 1) { $sites[1].id } else { $sites[0].id }
Write-Host "Targeting sites: $($sites[0].siteCode)" $(if ($sites.Count -gt 1) { "& $($sites[1].siteCode)" }) -ForegroundColor Cyan

# 2. Real-world Indian construction equipment fleet (Maharashtra)
$fleet = @(
    @{
        equipmentCode = "EQP-2027-001"; name = "JCB 3DX Plus Backhoe Loader"; category = "Excavator"
        makeModel = "JCB 3DX Plus EcoXpert (49 HP)"; registrationNumber = "MH-04-GC-4821"
        ownershipType = "Owned"; rentalVendorId = $null; rentalVendorName = $null
        purchaseDate = "2024-06-15"; purchaseCost = 3650000; hourlyRate = 850; dailyRentalRate = 6800
        status = "Available"; currentMeterHours = 1840.5; lastServiceDate = "2026-11-20"
        nextServiceDueDate = "2027-02-20"; nextServiceDueHours = 2250
        notes = "Thane yard owned machine - general trenching, foundation & loading"
        deployTo = $site1; operator = "Raju Yadav"; deployDate = "2026-12-18"
    },
    @{
        equipmentCode = "EQP-2027-002"; name = "Tata Hitachi EX 210 Infra Super+"; category = "Excavator"
        makeModel = "Tata Hitachi EX 210 LC (20T)"; registrationNumber = "MH-43-BG-9104"
        ownershipType = "Rented"; rentalVendorId = $null; rentalVendorName = "Sahyadri Earthmovers, Wagle Estate Thane"
        purchaseDate = $null; purchaseCost = 0; hourlyRate = 1850; dailyRentalRate = 14800
        status = "Available"; currentMeterHours = 3510.0; lastServiceDate = "2026-10-05"
        nextServiceDueDate = "2027-01-05"; nextServiceDueHours = 3500
        notes = "Dry hire + operator; diesel supplied by site. 500-hr service overdue."
        deployTo = $site1; operator = "Santosh Pawar"; deployDate = "2026-12-10"
    },
    @{
        equipmentCode = "EQP-2027-003"; name = "AJAX Fiori ARGO 4500 Self-Loader"; category = "Concrete Mixer"
        makeModel = "AJAX ARGO 4500 (4.5 CuM Batch)"; registrationNumber = "MH-04-DK-3318"
        ownershipType = "Owned"; rentalVendorId = $null; rentalVendorName = $null
        purchaseDate = "2025-02-10"; purchaseCost = 4200000; hourlyRate = 1600; dailyRentalRate = 12000
        status = "Available"; currentMeterHours = 1125.0; lastServiceDate = "2026-12-01"
        nextServiceDueDate = "2027-03-01"; nextServiceDueHours = 1500
        notes = "On-site M25/M30 concrete batching with digital weigh-batcher"
        deployTo = $site1; operator = "Prakash Shinde"; deployDate = "2026-12-22"
    },
    @{
        equipmentCode = "EQP-2027-004"; name = "Schwing Stetter AM 6 SHC2 Transit Mixer"; category = "Transit Mixer"
        makeModel = "Schwing Stetter 6 CuM on BharatBenz 2823C"; registrationNumber = "MH-01-CV-7742"
        ownershipType = "Rented"; rentalVendorId = $null; rentalVendorName = "Konkan Infra Rentals, Bhiwandi"
        purchaseDate = $null; purchaseCost = 0; hourlyRate = 0; dailyRentalRate = 14500
        status = "Available"; currentMeterHours = 2490.0; lastServiceDate = "2026-12-12"
        nextServiceDueDate = "2027-03-12"; nextServiceDueHours = 3000
        notes = "RMC haulage from Ghodbunder Rd batching plant to slab pours"
        deployTo = $site2; operator = "Imran Shaikh"; deployDate = "2026-12-26"
    },
    @{
        equipmentCode = "EQP-2027-005"; name = "Escorts HYDRA 15 Pick-n-Carry Crane"; category = "Tower Crane"
        makeModel = "Escorts HYDRA 15 (15 Ton)"; registrationNumber = "MH-04-JU-6025"
        ownershipType = "Rented"; rentalVendorId = $null; rentalVendorName = "Mahalaxmi Crane Services, Kalwa"
        purchaseDate = $null; purchaseCost = 0; hourlyRate = 0; dailyRentalRate = 22000
        status = "Available"; currentMeterHours = 1620.0; lastServiceDate = "2026-11-28"
        nextServiceDueDate = "2027-02-28"; nextServiceDueHours = 2000
        notes = "Steel rebar bundles, shuttering plates & precast shifting"
        deployTo = $site1; operator = "Mahesh Jadhav"; deployDate = "2026-12-29"
    },
    @{
        equipmentCode = "EQP-2027-006"; name = "Kirloskar Green 125 kVA Silent DG Set"; category = "Diesel Generator"
        makeModel = "KOEL KG1-125WS CPCB-IV+"; registrationNumber = "KOEL-125-MH2481"
        ownershipType = "Owned"; rentalVendorId = $null; rentalVendorName = $null
        purchaseDate = "2025-05-18"; purchaseCost = 1180000; hourlyRate = 450; dailyRentalRate = 3600
        status = "Available"; currentMeterHours = 940.0; lastServiceDate = "2026-12-15"
        nextServiceDueDate = "2027-03-15"; nextServiceDueHours = 1250
        notes = "Primary backup power for site hoists, vibrators & night pours"
        deployTo = $site1; operator = "Ganesh More"; deployDate = "2026-12-01"
    },
    @{
        equipmentCode = "EQP-2027-007"; name = "Case 1107EX Vibratory Soil Compactor"; category = "Vibrator / Compactor"
        makeModel = "Case 1107EX-D (11 Ton Single Drum)"; registrationNumber = "MH-12-PQ-5510"
        ownershipType = "Rented"; rentalVendorId = $null; rentalVendorName = "Deccan Roadways Hire, Pimpri-Chinchwad"
        purchaseDate = $null; purchaseCost = 0; hourlyRate = 1150; dailyRentalRate = 9200
        status = "Available"; currentMeterHours = 2115.0; lastServiceDate = "2026-10-18"
        nextServiceDueDate = "2027-01-18"; nextServiceDueHours = 2500
        notes = "Internal approach road & basement sub-base compaction"
        deployTo = $site2; operator = "Deepak Gaikwad"; deployDate = "2026-12-20"
    },
    @{
        equipmentCode = "EQP-2027-008"; name = "Tata Prima 2825.K 16 CuM Tipper"; category = "Dumper / Tipper"
        makeModel = "Tata Prima 2825.K BS6 Phase-2"; registrationNumber = "MH-43-BX-8840"
        ownershipType = "Owned"; rentalVendorId = $null; rentalVendorName = $null
        purchaseDate = "2024-09-04"; purchaseCost = 4850000; hourlyRate = 0; dailyRentalRate = 9500
        status = "Available"; currentMeterHours = 2985.0; lastServiceDate = "2026-09-25"
        nextServiceDueDate = "2026-12-30"; nextServiceDueHours = 3000
        notes = "Murum, aggregates & excavated debris haulage - parked at yard awaiting service"
        deployTo = $null; operator = $null; deployDate = $null
    },
    @{
        equipmentCode = "EQP-2027-009"; name = "Spartan SPM 42 Bar Bending & Cutting Set"; category = "Bar Bending / Cutting"
        makeModel = "Spartan SPM 42 + GQ42 Heavy Duty (Up to 32mm TMT)"; registrationNumber = "SPT-BB42-091"
        ownershipType = "Owned"; rentalVendorId = $null; rentalVendorName = $null
        purchaseDate = "2025-08-12"; purchaseCost = 340000; hourlyRate = 0; dailyRentalRate = 1800
        status = "Available"; currentMeterHours = 410.0; lastServiceDate = "2026-12-05"
        nextServiceDueDate = "2027-03-05"; nextServiceDueHours = 800
        notes = "Rebar yard fabrication for columns, beams & plinth"
        deployTo = $null; operator = $null; deployDate = $null
    },
    @{
        equipmentCode = "EQP-2027-010"; name = "ACE 15XW Passenger & Material Hoist"; category = "Scaffolding / Hoist"
        makeModel = "ACE Rack & Pinion 1.5 Ton Hoist"; registrationNumber = "ACE-HOIST-2025-14"
        ownershipType = "Rented"; rentalVendorId = $null; rentalVendorName = "Western Lift & Hoist, Rabale Navi Mumbai"
        purchaseDate = $null; purchaseCost = 0; hourlyRate = 0; dailyRentalRate = 6500
        status = "Available"; currentMeterHours = 780.0; lastServiceDate = "2026-12-10"
        nextServiceDueDate = "2027-03-10"; nextServiceDueHours = 1200
        notes = "High-rise tower vertical material transport (up to 24 floors)"
        deployTo = $null; operator = $null; deployDate = $null
    }
)

$idMap = @{}

foreach ($item in $fleet) {
    $body = @{
        equipmentCode       = $item.equipmentCode
        name                = $item.name
        category            = $item.category
        makeModel           = $item.makeModel
        registrationNumber  = $item.registrationNumber
        ownershipType       = $item.ownershipType
        rentalVendorId      = $item.rentalVendorId
        rentalVendorName    = $item.rentalVendorName
        purchaseDate        = $item.purchaseDate
        purchaseCost        = $item.purchaseCost
        hourlyRate          = $item.hourlyRate
        dailyRentalRate     = $item.dailyRentalRate
        status              = $item.status
        currentMeterHours   = $item.currentMeterHours
        lastServiceDate     = $item.lastServiceDate
        nextServiceDueDate  = $item.nextServiceDueDate
        nextServiceDueHours = $item.nextServiceDueHours
        notes               = $item.notes
    } | ConvertTo-Json -Depth 4

    try {
        $created = Invoke-RestMethod -Uri "$ApiBase/api/equipment" -Headers $headers -Method Post -Body $body
        $idMap[$item.equipmentCode] = $created.id
        Write-Host "  [+] Created $($item.equipmentCode) - $($item.name)" -ForegroundColor Green
    }
    catch {
        Write-Warning "  [!] Skipped $($item.equipmentCode): $($_.Exception.Message)"
        continue
    }

    if ($item.deployTo) {
        $depBody = @{
            siteId            = $item.deployTo
            deployedFrom      = $item.deployDate
            operatorName      = $item.operator
            dailyRateSnapshot = $item.dailyRentalRate
            notes             = "Mobilized for active civil works"
        } | ConvertTo-Json
        Invoke-RestMethod -Uri "$ApiBase/api/equipment/$($created.id)/deploy" -Headers $headers -Method Post -Body $depBody | Out-Null
        Write-Host "      -> Deployed to site" -ForegroundColor DarkGray
    }
}

# 3. Seed realistic daily usage & fuel logs (Thane/Mumbai diesel @ Rs. 98.00/L)
$usageLogs = @(
    @{ code = "EQP-2027-001"; siteId = $site1; logDate = "2026-12-31"; start = 1840.5; end = 1848.5; run = 8.0; idle = 0.5; fuel = 44.0; rate = 98.00; op = "Raju Yadav"; desc = "Footings excavation Wing A & murum backfilling" },
    @{ code = "EQP-2027-001"; siteId = $site1; logDate = "2027-01-02"; start = 1848.5; end = 1855.5; run = 7.0; idle = 1.0; fuel = 38.5; rate = 98.00; op = "Raju Yadav"; desc = "Storm-water drain trenching along east boundary" },
    @{ code = "EQP-2027-002"; siteId = $site1; logDate = "2027-01-01"; start = 3510.0; end = 3519.0; run = 9.0; idle = 0.5; fuel = 128.0; rate = 98.00; op = "Santosh Pawar"; desc = "Deep basement hard-rock excavation (Podium Level -2)" },
    @{ code = "EQP-2027-003"; siteId = $site1; logDate = "2027-01-02"; start = 1125.0; end = 1131.5; run = 6.5; idle = 1.0; fuel = 52.0; rate = 98.00; op = "Prakash Shinde"; desc = "M25 concrete batching for Wing B plinth beams (36 CuM)" },
    @{ code = "EQP-2027-005"; siteId = $site1; logDate = "2027-01-02"; start = 1620.0; end = 1626.0; run = 6.0; idle = 2.0; fuel = 32.0; rate = 98.00; op = "Mahesh Jadhav"; desc = "Unloading 18 MT Fe-550D TMT bars & shifting shuttering" },
    @{ code = "EQP-2027-006"; siteId = $site1; logDate = "2027-01-02"; start = 940.0;  end = 945.0;  run = 5.0; idle = 0.0; fuel = 65.0; rate = 98.00; op = "Ganesh More"; desc = "MSEDCL feeder outage backup during concrete pour" }
)

foreach ($u in $usageLogs) {
    if (-not $idMap.ContainsKey($u.code)) { continue }
    $logBody = @{
        equipmentId               = $idMap[$u.code]
        siteId                    = $u.siteId
        logDate                   = $u.logDate
        startMeterHours           = $u.start
        endMeterHours             = $u.end
        runningHours              = $u.run
        idleHours                 = $u.idle
        fuelLiters                = $u.fuel
        fuelRatePerLiter          = $u.rate
        usageOrRentalCostOverride = $null
        operatorName              = $u.op
        workDescription           = $u.desc
    } | ConvertTo-Json
    Invoke-RestMethod -Uri "$ApiBase/api/equipment/logs" -Headers $headers -Method Post -Body $logBody | Out-Null
    Write-Host "  [+] Logged $($u.run)h / $($u.fuel)L fuel for $($u.code) ($($u.logDate))" -ForegroundColor Yellow
}

# 4. Seed realistic maintenance tickets (Completed, InProgress, Scheduled)
$maintTickets = @(
    @{
        code = "EQP-2027-001"; siteId = $site1; type = "Preventive"; status = "Completed"
        serviceDate = "2026-12-20"; completedDate = "2026-12-20"; nextDueDate = "2027-02-20"; nextDueHours = 2250
        workshop = "JCB Authorized Service - Bhiwandi Bypass"; cost = 14800
        desc = "500-hr engine oil, fuel filter, hydraulic filter & bucket pin greasing"
    },
    @{
        code = "EQP-2027-007"; siteId = $site2; type = "Breakdown"; status = "InProgress"
        serviceDate = "2027-01-02"; completedDate = $null; nextDueDate = "2027-03-02"; nextDueHours = 2500
        workshop = "Shree Ganesh Hydraulics, Turbhe MIDC"; cost = 22500
        desc = "Drum vibration motor hydraulic hose rupture & seal replacement"
    },
    @{
        code = "EQP-2027-002"; siteId = $site1; type = "Preventive"; status = "Scheduled"
        serviceDate = "2027-01-05"; completedDate = $null; nextDueDate = "2027-04-05"; nextDueHours = 4000
        workshop = "Tata Hitachi Dealer Service - Navi Mumbai"; cost = 19500
        desc = "Scheduled 3500-hr hydraulic oil flush & track tension inspection"
    }
)

foreach ($m in $maintTickets) {
    if (-not $idMap.ContainsKey($m.code)) { continue }
    $mBody = @{
        equipmentId         = $idMap[$m.code]
        siteId              = $m.siteId
        maintenanceType     = $m.type
        status              = $m.status
        serviceDate         = $m.serviceDate
        completedDate       = $m.completedDate
        meterHoursAtService = $null
        nextDueDate         = $m.nextDueDate
        nextDueHours        = $m.nextDueHours
        workshopOrVendor    = $m.workshop
        cost                = $m.cost
        description         = $m.desc
    } | ConvertTo-Json
    Invoke-RestMethod -Uri "$ApiBase/api/equipment/maintenance" -Headers $headers -Method Post -Body $mBody | Out-Null
    Write-Host "  [+] Maintenance [$($m.status)] logged for $($m.code)" -ForegroundColor Magenta
}

Write-Host "`nDone! Refresh Equipment & Fleet in SiteLedger to view all 10 machines, 6 fuel logs & 3 maintenance records." -ForegroundColor Green