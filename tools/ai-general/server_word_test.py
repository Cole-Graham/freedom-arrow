"""tick_destruction is a number of income.py: it never goes to the game, and every number of income.py is on that list"""
import sys,os;sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)));import bridge as b,income as I
miss=[k for k in I.NAMES if k not in b.SERVER and k not in('income_factor',)];print('ok ' if not miss else 'BAD',miss);print('BAD',int(bool(miss)));sys.exit(bool(miss))
