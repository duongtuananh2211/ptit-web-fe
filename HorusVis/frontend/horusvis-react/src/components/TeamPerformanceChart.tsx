import React, { useState } from 'react';
import type { TeamPerformanceItem } from '../services/reportsService';

interface TeamPerformanceChartProps {
  performance: TeamPerformanceItem[];
  maxPoints: number;
  days: number;
  onDaysChange: (days: number) => void;
}

const periodOptions = [7, 30, 90];

const TeamPerformanceChart: React.FC<TeamPerformanceChartProps> = ({ performance, maxPoints, days, onDaysChange }) => {
  const [menuOpen, setMenuOpen] = useState(false);

  return (
    <div className="md:col-span-7 bg-surface-container-lowest p-8 rounded-xl border border-slate-100/50 shadow-sm">
      <div className="flex justify-between items-center mb-8">
        <div>
          <h3 className="text-lg font-bold text-on-surface">Team Performance</h3>
          <p className="text-sm text-on-surface-variant">Tasks completed and points per contributor (last {days} days)</p>
        </div>
        <div className="relative">
          <button
            type="button"
            className="w-8 h-8 flex items-center justify-center rounded-md bg-surface-container-low text-primary"
            aria-label="Choose report period"
            aria-expanded={menuOpen}
            title="Period for the whole report"
            onClick={() => setMenuOpen((open) => !open)}
          >
            <span className="material-symbols-outlined text-sm">calendar_today</span>
          </button>
          {menuOpen && (
            <div className="absolute right-0 top-10 z-20 w-36 rounded-md border border-outline-variant bg-surface-container-lowest py-1 shadow-lg">
              {periodOptions.map((option) => (
                <button
                  key={option}
                  type="button"
                  className={`block w-full px-3 py-2 text-left text-sm hover:bg-surface-container-low ${option === days ? 'font-bold text-primary' : ''}`}
                  aria-pressed={option === days}
                  onClick={() => {
                    onDaysChange(option);
                    setMenuOpen(false);
                  }}
                >
                  Last {option} days
                </button>
              ))}
            </div>
          )}
        </div>
      </div>
      <div className="space-y-6">
        {performance.map((contributor) => (
          <div key={contributor.userId}>
            <div className="flex justify-between text-sm mb-2">
              <span className="font-semibold text-on-surface">{contributor.fullName}</span>
              <span className="text-on-surface-variant">{contributor.tasksCompleted} tasks · {contributor.totalPoints} pts</span>
            </div>
            <div className="w-full h-8 bg-surface-container-low rounded-md overflow-hidden flex items-center px-1">
              <div className="h-6 primary-gradient rounded" style={{ width: `${maxPoints > 0 ? (contributor.totalPoints / maxPoints) * 100 : 0}%` }}></div>
            </div>
          </div>
        ))}
        {performance.length === 0 && <p className="text-sm text-on-surface-variant">No team performance data available.</p>}
      </div>
    </div>
  );
};

export default TeamPerformanceChart;
