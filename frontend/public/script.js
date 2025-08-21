// Configuration - Change these URLs based on your environment
const CONFIG = {
    API_BASE: window.location.hostname === 'localhost' 
        ? 'http://localhost:5000' 
        : `http://${window.location.hostname}:5000`,
    WS_URL: window.location.hostname === 'localhost' 
        ? 'ws://localhost:5000/ws' 
        : `ws://${window.location.hostname}:5000/ws`
};

// State management
let restInterval;
let websocket;
let restChart, wsChart;
let restData = [];
let wsData = [];
let restStats = { requests: 0, updates: 0, latencies: [], startTime: null };
let wsStats = { connections: 0, updates: 0, latencies: [], startTime: null };

// Initialize charts
function initCharts() {
    const chartConfig = {
        type: 'line',
        data: {
            labels: [],
            datasets: [{
                label: 'Temperature (°C)',
                data: [],
                borderColor: '#ff6b6b',
                backgroundColor: 'rgba(255, 107, 107, 0.1)',
                tension: 0.4,
                fill: true,
                pointRadius: 2,
                pointHoverRadius: 5
            }]
        },
        options: {
            responsive: true,
            maintainAspectRatio: false,
            animation: {
                duration: 0
            },
            interaction: {
                intersect: false,
                mode: 'index'
            },
            scales: {
                y: {
                    beginAtZero: false,
                    min: 0,
                    max: 100,
                    grid: {
                        color: 'rgba(0, 0, 0, 0.05)'
                    },
                    title: {
                        display: true,
                        text: 'Temperature (°C)'
                    }
                },
                x: {
                    display: false
                }
            },
            plugins: {
                legend: {
                    display: false
                },
                tooltip: {
                    backgroundColor: 'rgba(0, 0, 0, 0.8)',
                    titleColor: 'white',
                    bodyColor: 'white',
                    cornerRadius: 6
                }
            },
            elements: {
                point: {
                    radius: 0
                }
            }
        }
    };

    // REST Chart
    const restCtx = document.getElementById('restChart').getContext('2d');
    restChart = new Chart(restCtx, {
        ...chartConfig,
        data: {
            ...chartConfig.data,
            datasets: [{
                ...chartConfig.data.datasets[0],
                borderColor: '#ff6b6b',
                backgroundColor: 'rgba(255, 107, 107, 0.1)'
            }]
        }
    });

    // WebSocket Chart
    const wsCtx = document.getElementById('wsChart').getContext('2d');
    wsChart = new Chart(wsCtx, {
        ...chartConfig,
        data: {
            ...chartConfig.data,
            datasets: [{
                ...chartConfig.data.datasets[0],
                borderColor: '#4ecdc4',
                backgroundColor: 'rgba(78, 205, 196, 0.1)'
            }]
        }
    });
}

// REST API Functions
async function startRestPolling() {
    const btn = document.getElementById('restBtn');
    const status = document.getElementById('restStatus');
    
    if (restInterval) {
        clearInterval(restInterval);
        restInterval = null;
        btn.textContent = 'Start REST Polling';
        status.textContent = 'Stopped';
        status.className = 'status disconnected';
        return;
    }

    btn.textContent = 'Stop REST Polling';
    status.textContent = 'Polling...';
    status.className = 'status polling';
    restStats.startTime = Date.now();

    restInterval = setInterval(async () => {
        const startTime = Date.now();
        
        try {
            restStats.requests++;
            const response = await fetch(`${CONFIG.API_BASE}/api/temperature/latest`);
            
            if (!response.ok) {
                throw new Error(`HTTP ${response.status}`);
            }
            
            const data = await response.json();
            const latency = Date.now() - startTime;
            
            restStats.latencies.push(latency);
            if (restStats.latencies.length > 20) restStats.latencies.shift();

            updateRestUI(data, latency);
            restStats.updates++;
            
            status.textContent = 'Polling Active';
            status.className = 'status polling';
            
        } catch (error) {
            console.error('REST API Error:', error);
            status.textContent = `Error: ${error.message}`;
            status.className = 'status disconnected';
        }
    }, 3000);
}

function updateRestUI(data, latency) {
    document.getElementById('restTemp').textContent = `${data.temperature}°C`;
    document.getElementById('restRequests').textContent = restStats.requests;
    document.getElementById('restUpdates').textContent = restStats.updates;
    
    const avgLatency = restStats.latencies.reduce((a, b) => a + b, 0) / restStats.latencies.length;
    document.getElementById('restLatency').textContent = `${Math.round(avgLatency)}ms`;

    // Update efficiency metrics
    updateEfficiencyDisplay();

    // Update chart
    const time = new Date(data.timestamp).toLocaleTimeString();
    restChart.data.labels.push(time);
    restChart.data.datasets[0].data.push(data.temperature);
    
    if (restChart.data.labels.length > 30) {
        restChart.data.labels.shift();
        restChart.data.datasets[0].data.shift();
    }
    
    restChart.update('none');
}

// WebSocket Functions
function startWebSocket() {
    const btn = document.getElementById('wsBtn');
    const status = document.getElementById('wsStatus');
    
    if (websocket && websocket.readyState === WebSocket.OPEN) {
        websocket.close();
        btn.textContent = 'Start WebSocket';
        status.textContent = 'Disconnected';
        status.className = 'status disconnected';
        return;
    }

    try {
        wsStats.connections++;
        wsStats.startTime = Date.now();
        websocket = new WebSocket(CONFIG.WS_URL);
        
        websocket.onopen = () => {
            btn.textContent = 'Stop WebSocket';
            status.textContent = 'Connected';
            status.className = 'status connected';
            
            document.getElementById('wsConnections').textContent = wsStats.connections;
            
            // Send ping to keep connection alive
            setInterval(() => {
                if (websocket.readyState === WebSocket.OPEN) {
                    websocket.send('ping');
                }
            }, 30000);
        };

        websocket.onmessage = (event) => {
            try {
                const data = JSON.parse(event.data);
                
                if (event.data === 'pong') {
                    return; // Ignore pong responses
                }
                
                // Handle both single reading and array of readings
                if (Array.isArray(data)) {
                    data.forEach(reading => updateWSUI(reading, 0));
                } else {
                    const latency = Date.now() - new Date(data.timestamp).getTime();
                    wsStats.latencies.push(Math.abs(latency));
                    if (wsStats.latencies.length > 20) wsStats.latencies.shift();
                    
                    updateWSUI(data, latency);
                    wsStats.updates++;
                }
            } catch (error) {
                console.error('WebSocket data parsing error:', error);
            }
        };

        websocket.onclose = (event) => {
            btn.textContent = 'Start WebSocket';
            status.textContent = event.wasClean ? 'Disconnected' : 'Connection Lost';
            status.className = 'status disconnected';
        };

        websocket.onerror = (error) => {
            console.error('WebSocket error:', error);
            status.textContent = 'Connection Error';
            status.className = 'status disconnected';
        };

    } catch (error) {
        console.error('WebSocket connection error:', error);
        status.textContent = 'Connection Failed';
        status.className = 'status disconnected';
    }
}

function updateWSUI(data, latency) {
    document.getElementById('wsTemp').textContent = `${data.temperature}°C`;
    document.getElementById('wsUpdates').textContent = wsStats.updates;
    document.getElementById('wsConnections').textContent = wsStats.connections;
    
    if (wsStats.latencies.length > 0) {
        const avgLatency = wsStats.latencies.reduce((a, b) => a + b, 0) / wsStats.latencies.length;
        document.getElementById('wsLatency').textContent = `${Math.round(avgLatency)}ms`;
    }

    // Update efficiency metrics
    updateEfficiencyDisplay();

    // Update chart
    const time = new Date(data.timestamp).toLocaleTimeString();
    wsChart.data.labels.push(time);
    wsChart.data.datasets[0].data.push(data.temperature);
    
    if (wsChart.data.labels.length > 30) {
        wsChart.data.labels.shift();
        wsChart.data.datasets[0].data.shift();
    }
    
    wsChart.update('none');
}

// Efficiency comparison
function updateEfficiencyDisplay() {
    const efficiencySection = document.querySelector('.efficiency-highlight');
    if (!efficiencySection) return;

    const restRunTime = restStats.startTime ? (Date.now() - restStats.startTime) / 1000 : 0;
    const wsRunTime = wsStats.startTime ? (Date.now() - wsStats.startTime) / 1000 : 0;

    if (restRunTime > 10 && wsRunTime > 10) {
        const restUpdateRate = restStats.updates / restRunTime;
        const wsUpdateRate = wsStats.updates / wsRunTime;
        const efficiency = wsUpdateRate > 0 ? (wsUpdateRate / restUpdateRate).toFixed(1) : 'N/A';
        
        const avgRestLatency = restStats.latencies.length > 0 
            ? restStats.latencies.reduce((a, b) => a + b, 0) / restStats.latencies.length 
            : 0;
        const avgWsLatency = wsStats.latencies.length > 0 
            ? wsStats.latencies.reduce((a, b) => a + b, 0) / wsStats.latencies.length 
            : 0;

        efficiencySection.innerHTML = `
            <h3>🚀 Real-Time Performance Analysis</h3>
            <div style="display: grid; grid-template-columns: 1fr 1fr 1fr; gap: 20px; margin-top: 15px;">
                <div style="text-align: center;">
                    <div style="font-size: 2em; font-weight: bold;">${efficiency}x</div>
                    <div>Faster Updates</div>
                </div>
                <div style="text-align: center;">
                    <div style="font-size: 2em; font-weight: bold;">${Math.round(avgRestLatency - avgWsLatency)}ms</div>
                    <div>Lower Latency</div>
                </div>
                <div style="text-align: center;">
                    <div style="font-size: 2em; font-weight: bold;">${((1 - wsStats.connections / restStats.requests) * 100).toFixed(0)}%</div>
                    <div>Fewer Connections</div>
                </div>
            </div>
        `;
    }
}

// Health check function
async function checkSystemHealth() {
    try {
        const response = await fetch(`${CONFIG.API_BASE}/api/temperature/health`);
        const health = await response.json();
        
        console.log('System Health:', health);
        
        // Update UI with health info if needed
        if (health.connectedWebSocketClients !== undefined) {
            // Could show connected clients count somewhere
        }
    } catch (error) {
        console.warn('Health check failed:', error.message);
    }
}

// Initialize on page load
document.addEventListener('DOMContentLoaded', () => {
    initCharts();
    
    // Periodic health check
    setInterval(checkSystemHealth, 30000);
    
    // Initial health check
    setTimeout(checkSystemHealth, 1000);
    
    console.log('Temperature Monitoring Dashboard initialized');
    console.log('API Base:', CONFIG.API_BASE);
    console.log('WebSocket URL:', CONFIG.WS_URL);
});

// Auto-start demo (optional - remove in production)
// setTimeout(() => {
//     startWebSocket();
//     setTimeout(() => startRestPolling(), 2000);
// }, 3000);